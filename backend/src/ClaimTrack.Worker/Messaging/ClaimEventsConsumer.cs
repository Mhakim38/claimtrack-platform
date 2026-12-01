using System.Text.Json;
using ClaimTrack.Contracts;
using Confluent.Kafka;

namespace ClaimTrack.Worker.Messaging;

/// <summary>
/// Reads claims.events one message at a time and commits the offset only after the message
/// has been handled, so a crash causes a redelivery rather than a lost notification.
/// </summary>
public sealed class ClaimEventsConsumer(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<ClaimEventsConsumer> logger) : BackgroundService
{
    private const string GroupId = "claimtrack-worker";
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Consume() blocks the thread, so hand control back to the host before the loop starts.
        await Task.Yield();

        var config = new ConsumerConfig
        {
            BootstrapServers = configuration["Kafka:BootstrapServers"] ?? "localhost:9092",
            // The compose broker listens on IPv4 only; "localhost" may resolve to ::1 first.
            BrokerAddressFamily = BrokerAddressFamily.V4,
            GroupId = GroupId,
            EnableAutoCommit = false,
            // A new group starts from the beginning, so events published before it first ran are not missed.
            AutoOffsetReset = AutoOffsetReset.Earliest
        };

        using var consumer = new ConsumerBuilder<string, string>(config).Build();
        consumer.Subscribe(ClaimTopics.ClaimEvents);

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                ConsumeResult<string, string> result;
                try
                {
                    result = consumer.Consume(stoppingToken);
                }
                catch (ConsumeException ex)
                {
                    logger.LogWarning("Consume failed: {Reason}", ex.Error.Reason);
                    await Task.Delay(RetryDelay, stoppingToken);
                    continue;
                }

                await HandleWithRetryAsync(result, stoppingToken);

                try
                {
                    consumer.Commit(result);
                }
                catch (KafkaException ex)
                {
                    // The message will be delivered again and skipped as already processed.
                    logger.LogWarning("Commit failed: {Reason}", ex.Error.Reason);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        finally
        {
            // Leaves the group cleanly so its partitions are reassigned straight away.
            consumer.Close();
        }
    }

    /// <summary>
    /// Returns once the message is handled or found to be unreadable. Temporary failures
    /// (e.g. database down) are retried here, because moving on would skip the message.
    /// </summary>
    private async Task HandleWithRetryAsync(ConsumeResult<string, string> result, CancellationToken ct)
    {
        while (true)
        {
            try
            {
                // A fresh scope per attempt gives a clean DbContext.
                using var scope = scopeFactory.CreateScope();
                var handler = scope.ServiceProvider.GetRequiredService<ClaimEventHandler>();
                await handler.HandleAsync(result.Message.Value, ct);
                return;
            }
            catch (JsonException ex)
            {
                // Retrying cannot fix a bad message and would block the partition.
                logger.LogError(ex, "Skipping unreadable message at {Offset}", result.TopicPartitionOffset);
                return;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogError(ex, "Handling message at {Offset} failed, retrying", result.TopicPartitionOffset);
                await Task.Delay(RetryDelay, ct);
            }
        }
    }
}
