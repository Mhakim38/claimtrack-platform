using ClaimTrack.Api.Persistence;
using ClaimTrack.Contracts;
using Confluent.Kafka;

namespace ClaimTrack.Api.Messaging;

/// <summary>
/// Sends unsent outbox rows to Kafka, oldest first (see docs/events.md).
/// Delivery is at-least-once: if the process stops after Kafka accepted a message but before
/// SentAt was saved, the message is sent again and the consumer skips it by eventId.
/// </summary>
public sealed class OutboxPublisher(
    IServiceScopeFactory scopeFactory,
    IProducer<string, string> producer,
    ILogger<OutboxPublisher> logger) : BackgroundService
{
    private const int BatchSize = 20;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishPendingAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Usually the database being unavailable. Keep the Api running and try again.
                logger.LogError(ex, "Outbox poll failed");
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task PublishPendingAsync(CancellationToken ct)
    {
        // The DbContext behind the store is scoped, this service is a singleton: one scope per poll.
        using var scope = scopeFactory.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IOutboxStore>();

        var pending = await store.GetPendingAsync(BatchSize, ct);

        foreach (var message in pending)
        {
            try
            {
                await producer.ProduceAsync(
                    ClaimTopics.ClaimEvents,
                    new Message<string, string> { Key = message.ClaimId.ToString(), Value = message.Payload },
                    ct);

                message.SentAt = DateTimeOffset.UtcNow;
                message.LastError = null;
            }
            catch (KafkaException ex)
            {
                message.Attempts++;
                message.LastError = ex.Error.Reason;
                logger.LogWarning(ex, "Publishing event {EventId} failed (attempt {Attempts})",
                    message.Id, message.Attempts);
            }

            // Saved one at a time, so a crash can only repeat the message in flight.
            await store.SaveChangesAsync(ct);

            // Stop at the first failure: sending later rows would reorder a claim's events.
            if (message.SentAt is null)
                return;
        }
    }
}
