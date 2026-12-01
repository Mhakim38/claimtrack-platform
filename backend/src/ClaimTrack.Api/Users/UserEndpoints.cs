using ClaimTrack.Api.Auth;
using ClaimTrack.Api.Persistence;
using ClaimTrack.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Users;

public sealed record UserDto(Guid Id, string Name, Role Role, Market Market);

public sealed record PolicyDto(
    Guid Id, string PolicyNumber, ClaimType Product, Market Market, string Currency, decimal SumInsured,
    DateOnly InceptionDate, DateOnly ExpiryDate);

public static class UserEndpoints
{
    public static void MapUserEndpoints(this RouteGroupBuilder api)
    {
        // Seeded users for the dev "sign in as…" picker. No header needed (see docs/scope.md).
        api.MapGet("/users", async (ClaimTrackDbContext db, CancellationToken ct) =>
                await db.Users.AsNoTracking()
                    .OrderBy(u => u.Role).ThenBy(u => u.Name)
                    .Select(u => new UserDto(u.Id, u.Name, u.Role, u.Market))
                    .ToListAsync(ct))
            .WithTags("Users")
            .AllowAnonymous();

        api.MapGet("/me", async (HttpContext http, ClaimTrackDbContext db) =>
            {
                var me = await db.CurrentUserAsync(http.User, http.RequestAborted);
                return new UserDto(me.Id, me.Name, me.Role, me.Market);
            })
            .WithTags("Users")
            .RequireAuthorization();

        api.MapGet("/policies", async (HttpContext http, ClaimTrackDbContext db) =>
            {
                var myId = http.User.GetUserId();
                return await db.Policies.AsNoTracking()
                    .Where(p => p.HolderId == myId)
                    .OrderBy(p => p.PolicyNumber)
                    .Select(p => new PolicyDto(p.Id, p.PolicyNumber, p.Product, p.Market, p.Currency, p.SumInsured,
                        p.InceptionDate, p.ExpiryDate))
                    .ToListAsync(http.RequestAborted);
            })
            .WithTags("Policies")
            .RequireAuthorization(Policies.Claimant);
    }
}
