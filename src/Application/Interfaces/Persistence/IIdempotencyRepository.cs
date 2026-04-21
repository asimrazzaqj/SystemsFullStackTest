namespace Application.Interfaces.Persistence;

public record IdempotencyEntry(
    string Key,
    string RequestHash,
    Guid OrderId,
    DateTime CreatedAtUtc);

public interface IIdempotencyRepository
{
    Task<IdempotencyEntry?> GetAsync(string key, CancellationToken cancellationToken = default);
    Task TryRemoveAsync(string key, CancellationToken cancellationToken = default);
    Task<bool> TryInsertAsync(IdempotencyEntry entry, CancellationToken cancellationToken = default);
}
