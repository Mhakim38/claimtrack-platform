using ClaimTrack.Api.Auth;
using ClaimTrack.Api.Claims;
using ClaimTrack.Api.Persistence;
using ClaimTrack.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Dashboard;

public sealed record OfficerWorkload(
    Guid OfficerId, string OfficerName,
    int UnderReview, int AwaitingInformation, int Approved, int OpenTotal,
    int? OldestOpenDays, int SettledLast30Days, int RejectedLast30Days);

/// <summary>Submitted claims have no officer yet, so they're reported once, as the unassigned pile.</summary>
public sealed record WorkloadResponse(int Unassigned, int? OldestUnassignedDays, IReadOnlyList<OfficerWorkload> Officers);

public sealed record MarketExposure(Market Market, decimal Outstanding, int OpenCount);
public sealed record TypeExposure(ClaimType Type, decimal Outstanding, int OpenCount);

public sealed record CurrencyExposure(
    string Currency, decimal Outstanding, int OpenCount,
    IReadOnlyList<MarketExposure> ByMarket, IReadOnlyList<TypeExposure> ByType);

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this RouteGroupBuilder api)
    {
        var dashboard = api.MapGroup("/dashboard").WithTags("Dashboard").RequireAuthorization(Policies.Staff);
        dashboard.MapGet("/workload", GetWorkload);
        dashboard.MapGet("/exposure", GetExposure);
    }

    /// <summary>Per officer: open claims by status, age of the oldest open one, and closures in the last 30 days.</summary>
    private static async Task<WorkloadResponse> GetWorkload(HttpContext http, ClaimTrackDbContext db, TimeProvider clock)
    {
        var ct = http.RequestAborted;
        var me = await db.CurrentUserAsync(http.User, ct);
        var now = clock.GetUtcNow();
        var since = now.AddDays(-30);
        var claims = db.Claims.AsNoTracking().VisibleTo(me);

        // Counted in SQL (GROUP BY); only the small grouped rows come back.
        var open = await claims
            .Where(c => c.AssignedOfficerId != null &&
                        (c.Status == ClaimStatus.UnderReview || c.Status == ClaimStatus.AwaitingInformation || c.Status == ClaimStatus.Approved))
            .GroupBy(c => new { c.AssignedOfficerId, c.Status })
            .Select(g => new { OfficerId = g.Key.AssignedOfficerId!.Value, g.Key.Status, Count = g.Count(), Oldest = g.Min(c => c.SubmittedAt) })
            .ToListAsync(ct);

        // A closed claim doesn't change again, so UpdatedAt is when it was settled or rejected.
        var closed = await claims
            .Where(c => c.AssignedOfficerId != null && c.UpdatedAt >= since &&
                        (c.Status == ClaimStatus.Settled || c.Status == ClaimStatus.Rejected))
            .GroupBy(c => new { c.AssignedOfficerId, c.Status })
            .Select(g => new { OfficerId = g.Key.AssignedOfficerId!.Value, g.Key.Status, Count = g.Count() })
            .ToListAsync(ct);

        var unassigned = await claims
            .Where(c => c.Status == ClaimStatus.Submitted)
            .GroupBy(_ => 1)
            .Select(g => new { Count = g.Count(), Oldest = g.Min(c => c.SubmittedAt) })
            .FirstOrDefaultAsync(ct);

        var officers = await db.Users.AsNoTracking()
            .Where(u => u.Role == Role.Officer)
            .OrderBy(u => u.Name)
            .ToListAsync(ct);

        int OpenCount(Guid officerId, ClaimStatus status) =>
            open.Where(o => o.OfficerId == officerId && o.Status == status).Sum(o => o.Count);
        int ClosedCount(Guid officerId, ClaimStatus status) =>
            closed.Where(o => o.OfficerId == officerId && o.Status == status).Sum(o => o.Count);
        int? AgeInDays(DateTimeOffset? oldest) => oldest is { } at ? (int)(now - at).TotalDays : null;

        var rows = officers.Select(o =>
        {
            var mine = open.Where(x => x.OfficerId == o.Id).ToList();
            return new OfficerWorkload(
                o.Id, o.Name,
                OpenCount(o.Id, ClaimStatus.UnderReview),
                OpenCount(o.Id, ClaimStatus.AwaitingInformation),
                OpenCount(o.Id, ClaimStatus.Approved),
                mine.Sum(x => x.Count),
                AgeInDays(mine.Count > 0 ? mine.Min(x => x.Oldest) : null),
                ClosedCount(o.Id, ClaimStatus.Settled),
                ClosedCount(o.Id, ClaimStatus.Rejected));
        }).ToList();

        return new WorkloadResponse(unassigned?.Count ?? 0, AgeInDays(unassigned?.Oldest), rows);
    }

    /// <summary>
    /// Outstanding liability of open claims, per currency (no FX conversion, see docs/domain.md), broken down
    /// by market and type. Open claims are loaded and summed with <see cref="Claim.OutstandingLiability"/>, so the
    /// rule lives in the domain only. Fine at this scale; a large book would use a SQL view or a read model.
    /// </summary>
    private static async Task<IReadOnlyList<CurrencyExposure>> GetExposure(HttpContext http, ClaimTrackDbContext db)
    {
        var ct = http.RequestAborted;
        var me = await db.CurrentUserAsync(http.User, ct);
        var openClaims = await db.Claims.AsNoTracking().VisibleTo(me)
            .Where(c => c.Status != ClaimStatus.Settled && c.Status != ClaimStatus.Rejected)
            .ToListAsync(ct);

        return openClaims
            .GroupBy(c => c.Currency)
            .OrderBy(g => g.Key)
            .Select(byCurrency => new CurrencyExposure(
                byCurrency.Key,
                byCurrency.Sum(c => c.OutstandingLiability()),
                byCurrency.Count(),
                byCurrency.GroupBy(c => c.Market).OrderBy(g => g.Key)
                    .Select(g => new MarketExposure(g.Key, g.Sum(c => c.OutstandingLiability()), g.Count())).ToList(),
                byCurrency.GroupBy(c => c.Type).OrderBy(g => g.Key)
                    .Select(g => new TypeExposure(g.Key, g.Sum(c => c.OutstandingLiability()), g.Count())).ToList()))
            .ToList();
    }
}
