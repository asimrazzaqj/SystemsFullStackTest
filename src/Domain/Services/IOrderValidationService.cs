using Domain.Entities;

namespace Domain.Services;

public interface IOrderValidationService
{
    void ValidateOrderCreation(
        Parent parent,
        Student student,
        Canteen canteen,
        List<MenuItem> menuItems,
        DateTime fulfilmentDate,
        DateTime sydneyNow);
}
