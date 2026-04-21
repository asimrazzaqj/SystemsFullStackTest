using Application.Interfaces.Persistence;
using Domain.Entities;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Repositories;

public class IdempotencyRepository : IIdempotencyRepository
{
    private readonly ApplicationDbContext _context;

    public IdempotencyRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IdempotencyEntry?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        var entry = await _context.IdempotencyKeys
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Key == key, cancellationToken);

        return entry == null
            ? null
            : new IdempotencyEntry(entry.Key, entry.RequestHash, entry.OrderId, entry.CreatedAtUtc);
    }

    public async Task TryRemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        var entry = await _context.IdempotencyKeys.FirstOrDefaultAsync(x => x.Key == key, cancellationToken);
        if (entry == null)
            return;

        _context.IdempotencyKeys.Remove(entry);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> TryInsertAsync(IdempotencyEntry entry, CancellationToken cancellationToken = default)
    {
        _context.IdempotencyKeys.Add(new IdempotencyKey
        {
            Key = entry.Key,
            RequestHash = entry.RequestHash,
            OrderId = entry.OrderId,
            CreatedAtUtc = entry.CreatedAtUtc
        });

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // Unique constraint hit (key already exists)
            _context.ChangeTracker.Clear();
            return false;
        }
    }
}
