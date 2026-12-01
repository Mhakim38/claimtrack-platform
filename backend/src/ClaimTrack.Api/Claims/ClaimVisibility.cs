using ClaimTrack.Domain;

namespace ClaimTrack.Api.Claims;

public static class ClaimVisibility
{
    /// <summary>
    /// The ONE place that decides which claims a user can see.
    /// Claimants: only their own (anyone else's claim is a 404, so ids can't be probed).
    /// Officers and managers: all six markets, narrowed with the <c>market</c> filter. Limiting staff to their
    /// own market would be a change to this method only.
    /// </summary>
    public static IQueryable<Claim> VisibleTo(this IQueryable<Claim> claims, User user) =>
        user.Role == Role.Claimant ? claims.Where(c => c.ClaimantId == user.Id) : claims;
}
