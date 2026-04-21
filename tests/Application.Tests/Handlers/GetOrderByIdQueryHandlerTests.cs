using Application.DTOs;
using Application.Handlers;
using Application.Interfaces.Persistence;
using Application.Queries;
using Domain.Entities;
using FluentAssertions;
using Moq;
using NUnit.Framework;

namespace Application.Tests.Handlers;

public class GetOrderByIdQueryHandlerTests
{
    private readonly Mock<IOrderRepository> _orderRepositoryMock;
    private readonly GetOrderByIdQueryHandler _handler;

    public GetOrderByIdQueryHandlerTests()
    {
        _orderRepositoryMock = new Mock<IOrderRepository>();
        _handler = new GetOrderByIdQueryHandler(_orderRepositoryMock.Object);
    }

    [Test]
    public async Task Handle_WithExistingOrder_ShouldReturnOrderDto()
    {
        // Arrange
        var orderId = Guid.NewGuid();
        var parent = new Parent { Id = Guid.NewGuid(), Name = "Test Parent" };
        var student = new Student { Id = Guid.NewGuid(), Name = "Test Student" };
        var canteen = new Canteen { Id = Guid.NewGuid(), Name = "Test Canteen" };
        var menuItem = new MenuItem { Id = Guid.NewGuid(), Name = "Test Item", Price = 10m };
        
        var order = new Order
        {
            Id = orderId,
            ParentId = parent.Id,
            Parent = parent,
            StudentId = student.Id,
            Student = student,
            CanteenId = canteen.Id,
            Canteen = canteen,
            FulfilmentDate = DateTime.Today,
            CreatedAt = DateTime.UtcNow,
            Status = OrderStatus.Confirmed,
            TotalAmount = 20m,
            Items = new List<OrderItem>
            {
                new OrderItem
                {
                    Id = Guid.NewGuid(),
                    MenuItemId = menuItem.Id,
                    MenuItem = menuItem,
                    Quantity = 2,
                    UnitPrice = 10m
                }
            }
        };

        _orderRepositoryMock.Setup(x => x.GetByIdAsync(orderId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(order);

        var query = new GetOrderByIdQuery { OrderId = orderId };

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result!.Id.Should().Be(orderId);
        result.ParentId.Should().Be(parent.Id);
        result.StudentId.Should().Be(student.Id);
        result.CanteenId.Should().Be(canteen.Id);
        result.FulfilmentDate.Should().Be(DateTime.Today);
        result.Status.Should().Be("Confirmed");
        result.TotalAmount.Should().Be(20m);
        result.Items.Should().HaveCount(1);
        
        var item = result.Items.First();
        item.MenuItemId.Should().Be(menuItem.Id);
        item.MenuItemName.Should().Be("Test Item");
        item.Quantity.Should().Be(2);
        item.UnitPrice.Should().Be(10m);

        _orderRepositoryMock.Verify(x => x.GetByIdAsync(orderId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Handle_WithNonExistentOrder_ShouldReturnNull()
    {
        // Arrange
        var orderId = Guid.NewGuid();
        _orderRepositoryMock.Setup(x => x.GetByIdAsync(orderId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Order?)null);

        var query = new GetOrderByIdQuery { OrderId = orderId };

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        _orderRepositoryMock.Verify(x => x.GetByIdAsync(orderId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Handle_WithOrderWithNoItems_ShouldReturnOrderDtoWithEmptyItemsList()
    {
        // Arrange
        var orderId = Guid.NewGuid();
        var order = new Order
        {
            Id = orderId,
            ParentId = Guid.NewGuid(),
            StudentId = Guid.NewGuid(),
            CanteenId = Guid.NewGuid(),
            FulfilmentDate = DateTime.Today,
            CreatedAt = DateTime.UtcNow,
            Status = OrderStatus.Placed,
            TotalAmount = 0m,
            Items = new List<OrderItem>()
        };

        _orderRepositoryMock.Setup(x => x.GetByIdAsync(orderId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(order);

        var query = new GetOrderByIdQuery { OrderId = orderId };

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result!.Items.Should().BeEmpty();
        result.TotalAmount.Should().Be(0m);
        result.Status.Should().Be("Placed");
    }
}
