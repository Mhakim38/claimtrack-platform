using System.Security.Claims;
using ClaimTrack.Api.Auth;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Notifications;

public record NotificationResponse(Guid Id, Guid ClaimId, string Message, DateTimeOffset CreatedAt, bool Read);

public static class NotificationEndpoints
{
    private const int MaxResults = 50;

    public static IServiceCollection AddClaimantNotifications(
        this IServiceCollection services, IConfiguration configuration) =>
        services.AddDbContext<NotificationsReadDbContext>(options => options
            .UseNpgsql(configuration.GetConnectionString("ClaimTrack"))
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));

    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/notifications", GetOwnAsync)
            .WithTags("Notifications")
            .RequireAuthorization(Policies.Claimant) // unknown user → 401, staff → 403
            .Produces<List<NotificationResponse>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        return app;
    }

    private static async Task<IResult> GetOwnAsync(
        ClaimsPrincipal user, NotificationsReadDbContext db, CancellationToken ct)
    {
        var userId = user.GetUserId();

        // Filtering on the caller's id means nobody can read another user's notifications.
        var notifications = await db.Notifications
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(MaxResults)
            .Select(n => new NotificationResponse(n.Id, n.ClaimId, n.Message, n.CreatedAt, n.Read))
            .ToListAsync(ct);

        return Results.Ok(notifications);
    }
}
