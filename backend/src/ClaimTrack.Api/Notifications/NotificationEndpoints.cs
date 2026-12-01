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
            .Produces<List<NotificationResponse>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
        return app;
    }

    private static async Task<IResult> GetOwnAsync(
        HttpRequest request, NotificationsReadDbContext db, CancellationToken ct)
    {
        // TEMPORARY: replace with the Api's shared caller lookup, which also rejects unknown users.
        if (!Guid.TryParse(request.Headers["X-User-Id"], out var userId))
            return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Missing or invalid X-User-Id.");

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
