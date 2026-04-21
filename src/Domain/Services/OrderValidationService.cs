using Domain.Entities;

namespace Domain.Services;

public class OrderValidationService : IOrderValidationService
{
    public void ValidateOrderCreation(
        Parent parent,
        Student student,
        Canteen canteen,
        List<MenuItem> menuItems,
        DateTime fulfilmentDate,
        DateTime sydneyNow)
    {
        // Validate student belongs to parent
        if (student.ParentId != parent.Id)
        {
            throw new OrderValidationException("Student does not belong to the specified parent");
        }

        // Validate canteen is open on fulfilment date
        var dayOfWeek = fulfilmentDate.DayOfWeek;
        if (!canteen.IsOpenOnDay(dayOfWeek))
        {
            throw new OrderValidationException($"Canteen is not open on {dayOfWeek}");
        }

        // Validate cutoff time
        var cutoffTime = canteen.GetCutoffTimeForDay(dayOfWeek);
        if (cutoffTime.HasValue)
        {
            if (fulfilmentDate < sydneyNow.Date)
            {
                throw new OrderValidationException("Fulfilment date cannot be in the past");
            }

            if (fulfilmentDate == sydneyNow.Date && sydneyNow.TimeOfDay > cutoffTime.Value)
            {
                throw new OrderValidationException($"Order cutoff time ({cutoffTime.Value}) has passed");
            }
        }

        // Validate menu items belong to canteen and are in stock
        // Note: Stock validation with actual quantities happens at order item level
        foreach (var menuItem in menuItems)
        {
            if (menuItem.CanteenId != canteen.Id)
            {
                throw new OrderValidationException($"MenuItem {menuItem.Id} does not belong to the specified canteen");
            }
        }

        // Validate allergens
        if (!string.IsNullOrEmpty(student.Allergen))
        {
            foreach (var menuItem in menuItems)
            {
                if (menuItem.HasAllergen(student.Allergen))
                {
                    throw new OrderValidationException($"Menu item {menuItem.Name} contains allergen {student.Allergen} which the student is allergic to");
                }
            }
        }
    }
}

public class OrderValidationException : Exception
{
    public OrderValidationException(string message) : base(message) { }
}
