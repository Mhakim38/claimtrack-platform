using System.Text.Json;
using ClaimTrack.Contracts;
using ClaimTrack.Worker.Data;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Worker.Messaging;

/// <summary>Handles one message from claims.events. Safe to call again with the same event.</summary>
public class ClaimEventHandler(NotificationsDbContext db, ILogger<ClaimEventHandler> logger)
{
    /// <exception cref="JsonException">The message can never be processed.</exception>
    public async Task HandleAsync(string json, CancellationToken ct)
    {
        var envelope = JsonSerializer.Deserialize<ClaimEventEnvelope>(json, NotificationMessages.StrictJson)
            ?? throw new JsonException("Empty message.");

        if (await db.ProcessedEvents.AnyAsync(p => p.EventId == envelope.EventId, ct))
        {
            logger.LogInformation("Skipping event {EventId}: already processed", envelope.EventId);
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            UserId = envelope.ClaimantId,
            ClaimId = envelope.ClaimId,
            Message = NotificationMessages.For(envelope),
            CreatedAt = now
        };

        db.Notifications.Add(notification);
        db.ProcessedEvents.Add(new ProcessedEvent { EventId = envelope.EventId, ProcessedAt = now });

        // One SaveChanges = one transaction: both rows are written, or neither.
        await db.SaveChangesAsync(ct);

        // Stands in for sending an email or SMS.
        logger.LogInformation("Notify user {UserId}: {Message}", notification.UserId, notification.Message);
    }
}
