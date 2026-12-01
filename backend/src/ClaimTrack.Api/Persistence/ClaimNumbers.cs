using ClaimTrack.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Persistence;

/// <summary>Claim numbers look like CLM-MY-2026-000123 (docs/api-contract.md).</summary>
public static class ClaimNumbers
{
    /// <summary>
    /// The running number comes from one Postgres sequence: unique without locking, even under concurrent
    /// submissions. Gaps are possible (a rolled-back insert uses up a number), which is fine for a reference.
    /// </summary>
    public static async Task<string> NextAsync(ClaimTrackDbContext db, Market market, DateTimeOffset now, CancellationToken ct = default)
    {
        var next = await db.Database
            .SqlQueryRaw<long>($"SELECT nextval('{ClaimTrackDbContext.Schema}.{ClaimTrackDbContext.ClaimNumberSequence}') AS \"Value\"")
            .SingleAsync(ct);
        return Format(market, now.Year, next);
    }

    public static string Format(Market market, int year, long number) => $"CLM-{market}-{year}-{number:D6}";
}
