using Domain.Entities;
using Domain.Services;
using FluentAssertions;

namespace Domain.Tests.Services;

public class OrderValidationServiceTests
{
    private readonly OrderValidationService _validationService;

    public OrderValidationServiceTests()
    {
        _validationService = new OrderValidationService();
    }

    [Test]
    public void ValidateOrderCreation_WithValidData_ShouldNotThrow()
    {
        // Arrange
        var parent = new Parent { Id = Guid.NewGuid() };
        var student = new Student { Id = Guid.NewGuid(), ParentId = parent.Id };
        var canteen = new Canteen { Id = Guid.NewGuid() };
        canteen.Schedules.Add(new CanteenSchedule 
        { 
            Id = Guid.NewGuid(), 
            CanteenId = canteen.Id, 
            DayOfWeek = DateTime.Today.DayOfWeek,
            CutoffTime = DateTime.Now.TimeOfDay.Add(TimeSpan.FromHours(1))
        });
        var menuItem = new MenuItem { Id = Guid.NewGuid(), CanteenId = canteen.Id };
        var menuItems = new List<MenuItem> { menuItem };
        var fulfilmentDate = DateTime.Today;
        var sydneyNow = DateTime.Now;

        // Act & Assert
        var action = () => _validationService.ValidateOrderCreation(parent, student, canteen, menuItems, fulfilmentDate, sydneyNow);
        action.Should().NotThrow();
    }

    [Test]
    public void ValidateOrderCreation_WithStudentNotBelongingToParent_ShouldThrowException()
    {
        // Arrange
        var parent = new Parent { Id = Guid.NewGuid() };
        var student = new Student { Id = Guid.NewGuid(), ParentId = Guid.NewGuid() }; // Different parent
        var canteen = new Canteen { Id = Guid.NewGuid() };
        var menuItems = new List<MenuItem>();
        var fulfilmentDate = DateTime.Today;
        var sydneyNow = DateTime.Now;

        // Act & Assert
        var action = () => _validationService.ValidateOrderCreation(parent, student, canteen, menuItems, fulfilmentDate, sydneyNow);
        action.Should().Throw<OrderValidationException>()
            .WithMessage("Student does not belong to the specified parent");
    }

    [Test]
    public void ValidateOrderCreation_WithCanteenNotOpen_ShouldThrowException()
    {
        // Arrange
        var parent = new Parent { Id = Guid.NewGuid() };
        var student = new Student { Id = Guid.NewGuid(), ParentId = parent.Id };
        var canteen = new Canteen { Id = Guid.NewGuid() };
        // No schedule for today
        var menuItems = new List<MenuItem>();
        var fulfilmentDate = DateTime.Today;
        var sydneyNow = DateTime.Now;

        // Act & Assert
        var action = () => _validationService.ValidateOrderCreation(parent, student, canteen, menuItems, fulfilmentDate, sydneyNow);
        action.Should().Throw<OrderValidationException>()
            .WithMessage($"Canteen is not open on {DateTime.Today.DayOfWeek}");
    }

    [Test]
    public void ValidateOrderCreation_WithPastFulfilmentDate_ShouldThrowException()
    {
        // Arrange
        var parent = new Parent { Id = Guid.NewGuid() };
        var student = new Student { Id = Guid.NewGuid(), ParentId = parent.Id };
        var canteen = new Canteen { Id = Guid.NewGuid() };
        canteen.Schedules.Add(new CanteenSchedule 
        { 
            Id = Guid.NewGuid(), 
            CanteenId = canteen.Id, 
            DayOfWeek = DateTime.Today.AddDays(-1).DayOfWeek, // Schedule for yesterday
            CutoffTime = DateTime.Now.TimeOfDay.Add(TimeSpan.FromHours(1))
        });
        var menuItems = new List<MenuItem>();
        var fulfilmentDate = DateTime.Today.AddDays(-1); // Yesterday
        var sydneyNow = DateTime.Now;

        // Act & Assert
        var action = () => _validationService.ValidateOrderCreation(parent, student, canteen, menuItems, fulfilmentDate, sydneyNow);
        action.Should().Throw<OrderValidationException>()
            .WithMessage("Fulfilment date cannot be in the past");
    }

    [Test]
    public void ValidateOrderCreation_AfterCutoffTime_ShouldThrowException()
    {
        // Arrange
        var parent = new Parent { Id = Guid.NewGuid() };
        var student = new Student { Id = Guid.NewGuid(), ParentId = parent.Id };
        var canteen = new Canteen { Id = Guid.NewGuid() };
        var pastCutoff = DateTime.Now.TimeOfDay.Subtract(TimeSpan.FromMinutes(1));
        canteen.Schedules.Add(new CanteenSchedule 
        { 
            Id = Guid.NewGuid(), 
            CanteenId = canteen.Id, 
            DayOfWeek = DateTime.Today.DayOfWeek,
            CutoffTime = pastCutoff
        });
        var menuItems = new List<MenuItem>();
        var fulfilmentDate = DateTime.Today;
        var sydneyNow = DateTime.Now;

        // Act & Assert
        var action = () => _validationService.ValidateOrderCreation(parent, student, canteen, menuItems, fulfilmentDate, sydneyNow);
        action.Should().Throw<OrderValidationException>()
            .WithMessage($"Order cutoff time ({pastCutoff}) has passed");
    }

    [Test]
    public void ValidateOrderCreation_WithMenuItemFromDifferentCanteen_ShouldThrowException()
    {
        // Arrange
        var parent = new Parent { Id = Guid.NewGuid() };
        var student = new Student { Id = Guid.NewGuid(), ParentId = parent.Id };
        var canteen = new Canteen { Id = Guid.NewGuid() };
        canteen.Schedules.Add(new CanteenSchedule 
        { 
            Id = Guid.NewGuid(), 
            CanteenId = canteen.Id, 
            DayOfWeek = DateTime.Today.DayOfWeek,
            CutoffTime = DateTime.Now.TimeOfDay.Add(TimeSpan.FromHours(1))
        });
        var menuItem = new MenuItem { Id = Guid.NewGuid(), CanteenId = Guid.NewGuid() }; // Different canteen
        var menuItems = new List<MenuItem> { menuItem };
        var fulfilmentDate = DateTime.Today;
        var sydneyNow = DateTime.Now;

        // Act & Assert
        var action = () => _validationService.ValidateOrderCreation(parent, student, canteen, menuItems, fulfilmentDate, sydneyNow);
        action.Should().Throw<OrderValidationException>()
            .WithMessage($"MenuItem {menuItem.Id} does not belong to the specified canteen");
    }

    [Test]
    public void ValidateOrderCreation_WithAllergenConflict_ShouldThrowException()
    {
        // Arrange
        var parent = new Parent { Id = Guid.NewGuid() };
        var student = new Student { Id = Guid.NewGuid(), ParentId = parent.Id, Allergen = "nuts" };
        var canteen = new Canteen { Id = Guid.NewGuid() };
        canteen.Schedules.Add(new CanteenSchedule 
        { 
            Id = Guid.NewGuid(), 
            CanteenId = canteen.Id, 
            DayOfWeek = DateTime.Today.DayOfWeek,
            CutoffTime = DateTime.Now.TimeOfDay.Add(TimeSpan.FromHours(1))
        });
        var menuItem = new MenuItem 
        { 
            Id = Guid.NewGuid(), 
            CanteenId = canteen.Id,
            Name = "Test Item",
            AllergenTags = new List<string> { "nuts" }
        };
        var menuItems = new List<MenuItem> { menuItem };
        var fulfilmentDate = DateTime.Today;
        var sydneyNow = DateTime.Now;

        // Act & Assert
        var action = () => _validationService.ValidateOrderCreation(parent, student, canteen, menuItems, fulfilmentDate, sydneyNow);
        action.Should().Throw<OrderValidationException>()
            .WithMessage($"Menu item {menuItem.Name} contains allergen {student.Allergen} which the student is allergic to");
    }

    [Test]
    public void ValidateOrderCreation_WithNoAllergenConflict_ShouldNotThrow()
    {
        // Arrange
        var parent = new Parent { Id = Guid.NewGuid() };
        var student = new Student { Id = Guid.NewGuid(), ParentId = parent.Id, Allergen = "dairy" };
        var canteen = new Canteen { Id = Guid.NewGuid() };
        canteen.Schedules.Add(new CanteenSchedule 
        { 
            Id = Guid.NewGuid(), 
            CanteenId = canteen.Id, 
            DayOfWeek = DateTime.Today.DayOfWeek,
            CutoffTime = DateTime.Now.TimeOfDay.Add(TimeSpan.FromHours(1))
        });
        var menuItem = new MenuItem 
        { 
            Id = Guid.NewGuid(), 
            CanteenId = canteen.Id,
            Name = "Test Item",
            AllergenTags = new List<string> { "nuts" } // Different allergen
        };
        var menuItems = new List<MenuItem> { menuItem };
        var fulfilmentDate = DateTime.Today;
        var sydneyNow = DateTime.Now;

        // Act & Assert
        var action = () => _validationService.ValidateOrderCreation(parent, student, canteen, menuItems, fulfilmentDate, sydneyNow);
        action.Should().NotThrow();
    }
}
