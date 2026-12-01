using ClaimTrack.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Messaging;

/// <summary>What the publisher needs from the database.</summary>
public interface IOutboxStore
{
    /// <summary>Unsent messages, oldest first.</summary>
    Task<List<OutboxMessage>> GetPendingAsync(int batchSize, CancellationToken ct);

    /// <summary>Persists changes made to the returned messages.</summary>
    Task SaveChangesAsync(CancellationToken ct);
}

/// <summary>Works with any DbContext whose model includes <see cref="OutboxMessage"/>.</summary>
public sealed class EfOutboxStore(DbContext db) : IOutboxStore
{
    public Task<List<OutboxMessage>> GetPendingAsync(int batchSize, CancellationToken ct) =>
        db.Set<OutboxMessage>()
            .Where(m => m.SentAt == null)
            .OrderBy(m => m.OccurredAt)
            .Take(batchSize)
            .ToListAsync(ct);

    public Task SaveChangesAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}
