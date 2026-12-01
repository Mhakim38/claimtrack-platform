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
        var message = NotificationMessages.For(envelope);

        if (message is not null)
        {
            db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = envelope.ClaimantId,
                ClaimId = envelope.ClaimId,
                Message = message,
                CreatedAt = now
            });
        }

        db.ProcessedEvents.Add(new ProcessedEvent { EventId = envelope.EventId, ProcessedAt = now });

        // One SaveChanges = one transaction: both rows are written, or neither.
        await db.SaveChangesAsync(ct);

        if (message is not null)
        {
            // Stands in for sending an email or SMS.
            logger.LogInformation("Notify user {UserId}: {Message}", envelope.ClaimantId, message);
        }
    }
}
