using Domain.Entities;

namespace Application.Interfaces.Persistence;

public interface IParentRepository : IRepository<Parent>
{
    Task<Parent?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
}

