using Application.Commands;
using Application.DTOs;
using Application.Handlers;
using Application.Interfaces;
using Application.Interfaces.Persistence;
using Domain.Entities;
using Domain.Services;
using FluentAssertions;
using MediatR;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;

namespace Application.Tests.Handlers;

public class CreateOrderCommandHandlerTests
{
    private readonly Mock<IOrderRepository> _orderRepositoryMock;
    private readonly Mock<IParentRepository> _parentRepositoryMock;
    private readonly Mock<IRepository<Student>> _studentRepositoryMock;
    private readonly Mock<IRepository<Canteen>> _canteenRepositoryMock;
    private readonly Mock<IRepository<MenuItem>> _menuItemRepositoryMock;
    private readonly Mock<IUnitOfWork> _unitOfWorkMock;
    private readonly Mock<IIdempotencyRepository> _idempotencyRepositoryMock;
    private readonly Mock<IDateTimeProvider> _dateTimeProviderMock;
    private readonly Mock<IOrderValidationService> _validationServiceMock;
    private readonly Mock<ITimeZoneService> _timeZoneServiceMock;
    private readonly Mock<ILogger<CreateOrderCommandHandler>> _loggerMock;
    private readonly CreateOrderCommandHandler _handler;

    public CreateOrderCommandHandlerTests()
    {
        _orderRepositoryMock = new Mock<IOrderRepository>();
        _parentRepositoryMock = new Mock<IParentRepository>();
        _studentRepositoryMock = new Mock<IRepository<Student>>();
        _canteenRepositoryMock = new Mock<IRepository<Canteen>>();
        _menuItemRepositoryMock = new Mock<IRepository<MenuItem>>();
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _idempotencyRepositoryMock = new Mock<IIdempotencyRepository>();
        _dateTimeProviderMock = new Mock<IDateTimeProvider>();
        _validationServiceMock = new Mock<IOrderValidationService>();
        _timeZoneServiceMock = new Mock<ITimeZoneService>();
        _loggerMock = new Mock<ILogger<CreateOrderCommandHandler>>();

        _handler = new CreateOrderCommandHandler(
            _orderRepositoryMock.Object,
            _parentRepositoryMock.Object,
            _studentRepositoryMock.Object,
            _canteenRepositoryMock.Object,
            _menuItemRepositoryMock.Object,
            _unitOfWorkMock.Object,
            _idempotencyRepositoryMock.Object,
            _dateTimeProviderMock.Object,
            _validationServiceMock.Object,
            _timeZoneServiceMock.Object,
            _loggerMock.Object);
    }

    [Test]
    public async Task Handle_WithValidOrder_ShouldCreateOrderSuccessfully()
    {
        // Arrange
        var now = DateTime.UtcNow;
        _dateTimeProviderMock.Setup(x => x.UtcNow).Returns(now);
        _timeZoneServiceMock.Setup(x => x.GetSydneyTime(now)).Returns(now);

        var parent = new Parent { Id = Guid.NewGuid(), WalletBalance = 100m };
        var student = new Student { Id = Guid.NewGuid(), ParentId = parent.Id };
        var canteen = new Canteen { Id = Guid.NewGuid() };
        var menuItem = new MenuItem { Id = Guid.NewGuid(), Price = 10m, CanteenId = canteen.Id, DailyStockCount = 10 };

        _parentRepositoryMock.Setup(x => x.GetByIdAsync(parent.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(parent);
        _studentRepositoryMock.Setup(x => x.GetByIdAsync(student.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(student);
        _canteenRepositoryMock.Setup(x => x.GetByIdAsync(canteen.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(canteen);
        _menuItemRepositoryMock.Setup(x => x.GetByIdAsync(menuItem.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(menuItem);

        // Setup validation service to not throw for valid data
        _validationServiceMock.Setup(x => x.ValidateOrderCreation(
            It.IsAny<Parent>(), It.IsAny<Student>(), It.IsAny<Canteen>(),
            It.IsAny<List<MenuItem>>(), It.IsAny<DateTime>(), It.IsAny<DateTime>()));

        var command = new CreateOrderCommand
        {
            Order = new CreateOrderDto
            {
                ParentId = parent.Id,
                StudentId = student.Id,
                CanteenId = canteen.Id,
                FulfilmentDate = DateTime.Today,
                Items = new List<OrderItemDto>
                {
                    new() { MenuItemId = menuItem.Id, Quantity = 2 }
                }
            }
        };

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.TotalAmount.Should().Be(20m);
        result.Status.Should().Be("Confirmed");

        _unitOfWorkMock.Verify(x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.AtLeastOnce);
        _unitOfWorkMock.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWorkMock.Verify(x => x.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
        _orderRepositoryMock.Verify(x => x.AddAsync(It.IsAny<Order>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Handle_WithIdempotencyKey_ShouldHandleIdempotencyCorrectly()
    {
        // Arrange
        var now = DateTime.UtcNow;
        var idempotencyKey = Guid.NewGuid().ToString();
        _dateTimeProviderMock.Setup(x => x.UtcNow).Returns(now);
        _timeZoneServiceMock.Setup(x => x.GetSydneyTime(now)).Returns(now);

        var parent = new Parent { Id = Guid.NewGuid(), WalletBalance = 100m };
        var student = new Student { Id = Guid.NewGuid(), ParentId = parent.Id };
        var canteen = new Canteen { Id = Guid.NewGuid() };
        var menuItem = new MenuItem { Id = Guid.NewGuid(), Price = 10m, CanteenId = canteen.Id };
        var existingOrder = new Order { Id = Guid.NewGuid(), TotalAmount = 20m };

        _parentRepositoryMock.Setup(x => x.GetByIdAsync(parent.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(parent);
        _studentRepositoryMock.Setup(x => x.GetByIdAsync(student.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(student);
        _canteenRepositoryMock.Setup(x => x.GetByIdAsync(canteen.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(canteen);
        _menuItemRepositoryMock.Setup(x => x.GetByIdAsync(menuItem.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(menuItem);
        _orderRepositoryMock.Setup(x => x.GetByIdAsync(existingOrder.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingOrder);

        var command = new CreateOrderCommand
        {
            Order = new CreateOrderDto
            {
                ParentId = parent.Id,
                StudentId = student.Id,
                CanteenId = canteen.Id,
                FulfilmentDate = DateTime.Today,
                Items = new List<OrderItemDto>
                {
                    new() { MenuItemId = menuItem.Id, Quantity = 2 }
                }
            },
            IdempotencyKey = idempotencyKey
        };

        // Use a simple hash that will match the computed hash for this test
        var requestJson = System.Text.Json.JsonSerializer.Serialize(command.Order, new System.Text.Json.JsonSerializerOptions
        {
            PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
        });
        var hashBytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(requestJson));
        var computedHash = Convert.ToHexString(hashBytes);
        
        var idempotencyEntry = new IdempotencyEntry(idempotencyKey, computedHash, existingOrder.Id, now);
        _idempotencyRepositoryMock.Setup(x => x.GetAsync(idempotencyKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(idempotencyEntry);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result.Id.Should().Be(existingOrder.Id);

        _unitOfWorkMock.Verify(x => x.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
        _orderRepositoryMock.Verify(x => x.AddAsync(It.IsAny<Order>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task Handle_WithNonExistentParent_ShouldThrowException()
    {
        // Arrange
        var parentId = Guid.NewGuid();
        _parentRepositoryMock.Setup(x => x.GetByIdAsync(parentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Parent?)null);

        var command = new CreateOrderCommand
        {
            Order = new CreateOrderDto
            {
                ParentId = parentId,
                StudentId = Guid.NewGuid(),
                CanteenId = Guid.NewGuid(),
                FulfilmentDate = DateTime.Today,
                Items = new List<OrderItemDto>()
            }
        };

        // Act & Assert
        var action = async () => await _handler.Handle(command, CancellationToken.None);
        await action.Should().ThrowAsync<Domain.Exceptions.OrderValidationException>()
            .WithMessage($"Parent with id {parentId} not found");
    }

    [Test]
    public async Task Handle_WithValidationFailure_ShouldRollbackTransaction()
    {
        // Arrange
        var now = DateTime.UtcNow;
        _dateTimeProviderMock.Setup(x => x.UtcNow).Returns(now);
        _timeZoneServiceMock.Setup(x => x.GetSydneyTime(now)).Returns(now);

        var parent = new Parent { Id = Guid.NewGuid(), WalletBalance = 100m };
        var student = new Student { Id = Guid.NewGuid(), ParentId = parent.Id };
        var canteen = new Canteen { Id = Guid.NewGuid() };

        _parentRepositoryMock.Setup(x => x.GetByIdAsync(parent.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(parent);
        _studentRepositoryMock.Setup(x => x.GetByIdAsync(student.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(student);
        _canteenRepositoryMock.Setup(x => x.GetByIdAsync(canteen.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(canteen);

        _validationServiceMock.Setup(x => x.ValidateOrderCreation(
            It.IsAny<Parent>(), It.IsAny<Student>(), It.IsAny<Canteen>(),
            It.IsAny<List<MenuItem>>(), It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .Throws(new Domain.Exceptions.OrderValidationException("Validation failed"));

        var command = new CreateOrderCommand
        {
            Order = new CreateOrderDto
            {
                ParentId = parent.Id,
                StudentId = student.Id,
                CanteenId = canteen.Id,
                FulfilmentDate = DateTime.Today,
                Items = new List<OrderItemDto>()
            }
        };

        // Act & Assert
        var action = async () => await _handler.Handle(command, CancellationToken.None);
        await action.Should().ThrowAsync<Domain.Exceptions.OrderValidationException>();

        _unitOfWorkMock.Verify(x => x.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }
}
