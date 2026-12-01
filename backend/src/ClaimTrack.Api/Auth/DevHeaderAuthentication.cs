using System.Security.Claims;
using System.Text.Encodings.Web;
using ClaimTrack.Api.Persistence;
using ClaimTrack.Domain;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ClaimTrack.Api.Auth;

/// <summary>
/// DEVELOPMENT-ONLY identity: the caller says who they are with an <c>X-User-Id</c> header holding a seeded
/// user's id. This is a deliberate scope cut (docs/scope.md), not a security design. Production would swap
/// this one handler for JWT bearer (OIDC); the endpoints and policies stay the same.
/// Missing header → 401, unknown user → 401, wrong role for an endpoint → 403.
/// </summary>
public class DevHeaderAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder, ClaimTrackDbContext db)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "DevHeader";
    public const string HeaderName = "X-User-Id";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var value))
            return AuthenticateResult.NoResult();
        if (!Guid.TryParse(value, out var userId))
            return AuthenticateResult.Fail($"{HeaderName} is not a valid id.");

        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, Context.RequestAborted);
        if (user is null)
            return AuthenticateResult.Fail("Unknown user.");

        var identity = new ClaimsIdentity(
            [new System.Security.Claims.Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
             new System.Security.Claims.Claim(ClaimTypes.Role, user.Role.ToString())],
            SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }
}

public static class Policies
{
    public const string Claimant = nameof(Claimant);

    /// <summary>Officers and managers: queue, claim detail, dashboards. Who may ACT is decided by the domain.</summary>
    public const string Staff = nameof(Staff);

    public static void AddClaimTrackPolicies(this Microsoft.AspNetCore.Authorization.AuthorizationBuilder builder) => builder
        .AddPolicy(Claimant, p => p.RequireRole(nameof(Role.Claimant)))
        .AddPolicy(Staff, p => p.RequireRole(nameof(Role.Officer), nameof(Role.Manager)));
}

public static class CurrentUserExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>The signed-in user as a domain object (the auth handler already proved it exists).</summary>
    public static async Task<User> CurrentUserAsync(this ClaimTrackDbContext db, ClaimsPrincipal principal, CancellationToken ct) =>
        await db.Users.AsNoTracking().SingleAsync(u => u.Id == principal.GetUserId(), ct);
}
