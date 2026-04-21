using Domain.Entities;
using Domain.Services;
using FluentAssertions;
using Moq;

namespace Domain.Tests;

public class OrderTests
{
    [Test]
    public void Confirm_WithPlacedStatus_ShouldChangeToConfirmed()
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            Status = OrderStatus.Placed
        };

        order.Confirm();

        order.Status.Should().Be(OrderStatus.Confirmed);
    }

    [Test]
    public void Confirm_WithNonPlacedStatus_ShouldThrowException()
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            Status = OrderStatus.Confirmed
        };

        var action = () => order.Confirm();

        action.Should().Throw<InvalidOperationException>()
            .WithMessage("Only placed orders can be confirmed");
    }

    [Test]
    public void CalculateTotal_WithMultipleItems_ShouldReturnCorrectTotal()
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            Items = new List<OrderItem>
            {
                new OrderItem { Quantity = 2, UnitPrice = 10.00m },
                new OrderItem { Quantity = 3, UnitPrice = 5.00m }
            }
        };

        var total = order.CalculateTotal();

        total.Should().Be(35.00m);
    }

    [Test]
    public void CalculateTotal_WithNoItems_ShouldReturnZero()
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            Items = new List<OrderItem>()
        };

        var total = order.CalculateTotal();

        total.Should().Be(0m);
    }

    [Test]
    public void Create_WithValidData_ShouldCreateOrderWithCorrectProperties()
    {
        // Arrange
        var orderId = Guid.NewGuid();
        var parent = new Parent { Id = Guid.NewGuid(), WalletBalance = 100m };
        var student = new Student { Id = Guid.NewGuid(), ParentId = parent.Id, Parent = parent };
        var canteen = new Canteen { Id = Guid.NewGuid() };
        var menuItem = new MenuItem { Id = Guid.NewGuid(), Price = 10m, DailyStockCount = 10 };
        var orderItems = new List<OrderItem>
        {
            new OrderItem { Id = Guid.NewGuid(), MenuItem = menuItem, Quantity = 2, UnitPrice = 10m }
        };
        var createdAt = DateTime.UtcNow;
        var validationService = new Mock<IOrderValidationService>();
        var timeZoneService = new Mock<ITimeZoneService>();
        timeZoneService.Setup(x => x.GetSydneyTime(createdAt)).Returns(createdAt);

        // Act
        var order = Order.Create(orderId, parent, student, canteen, DateTime.Today, 
            orderItems, 20m, createdAt, validationService.Object, timeZoneService.Object);

        // Assert
        order.Id.Should().Be(orderId);
        order.ParentId.Should().Be(parent.Id);
        order.StudentId.Should().Be(student.Id);
        order.CanteenId.Should().Be(canteen.Id);
        order.TotalAmount.Should().Be(20m);
        order.Status.Should().Be(OrderStatus.Confirmed);
        order.CreatedAt.Should().Be(createdAt);
        order.Items.Should().HaveCount(1);
        parent.WalletBalance.Should().Be(80m); // Should be debited
        menuItem.DailyStockCount.Should().Be(8); // Should be decremented
        validationService.Verify(x => x.ValidateOrderCreation(
            parent, student, canteen, It.IsAny<List<MenuItem>>(), DateTime.Today, createdAt), Times.Once);
    }

    [Test]
    public void Create_WithValidationFailure_ShouldThrowException()
    {
        // Arrange
        var orderId = Guid.NewGuid();
        var parent = new Parent { Id = Guid.NewGuid() };
        var student = new Student { Id = Guid.NewGuid() };
        var canteen = new Canteen { Id = Guid.NewGuid() };
        var orderItems = new List<OrderItem>();
        var createdAt = DateTime.UtcNow;
        var validationService = new Mock<IOrderValidationService>();
        var timeZoneService = new Mock<ITimeZoneService>();
        
        validationService.Setup(x => x.ValidateOrderCreation(
            It.IsAny<Parent>(), It.IsAny<Student>(), It.IsAny<Canteen>(), 
            It.IsAny<List<MenuItem>>(), It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .Throws(new OrderValidationException("Validation failed"));

        // Act & Assert
        var action = () => Order.Create(orderId, parent, student, canteen, DateTime.Today,
            orderItems, 0m, createdAt, validationService.Object, timeZoneService.Object);

        action.Should().Throw<OrderValidationException>().WithMessage("Validation failed");
    }

    [Test]
    public void Create_WithInsufficientStock_ShouldThrowException()
    {
        // Arrange
        var orderId = Guid.NewGuid();
        var parent = new Parent { Id = Guid.NewGuid() };
        var student = new Student { Id = Guid.NewGuid() };
        var canteen = new Canteen { Id = Guid.NewGuid() };
        var menuItem = new MenuItem { Id = Guid.NewGuid(), Price = 10m, DailyStockCount = 1 };
        var orderItems = new List<OrderItem>
        {
            new OrderItem { Id = Guid.NewGuid(), MenuItem = menuItem, Quantity = 5, UnitPrice = 10m }
        };
        var createdAt = DateTime.UtcNow;
        var validationService = new Mock<IOrderValidationService>();
        var timeZoneService = new Mock<ITimeZoneService>();
        timeZoneService.Setup(x => x.GetSydneyTime(createdAt)).Returns(createdAt);

        // Act & Assert
        var action = () => Order.Create(orderId, parent, student, canteen, DateTime.Today,
            orderItems, 50m, createdAt, validationService.Object, timeZoneService.Object);

        action.Should().Throw<OrderValidationException>().WithMessage("Insufficient stock for menu item *");
    }
}

