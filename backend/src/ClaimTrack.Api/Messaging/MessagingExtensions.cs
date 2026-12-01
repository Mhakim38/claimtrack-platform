using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Messaging;

public static class MessagingExtensions
{
    /// <summary>
    /// Publishes the outbox rows held by <typeparamref name="TContext"/> to Kafka.
    /// </summary>
    public static IServiceCollection AddOutboxPublisher<TContext>(
        this IServiceCollection services, IConfiguration configuration)
        where TContext : DbContext
    {
        var config = new ProducerConfig
        {
            BootstrapServers = configuration["Kafka:BootstrapServers"] ?? "localhost:9092",
            // The compose broker listens on IPv4 only; "localhost" may resolve to ::1 first.
            BrokerAddressFamily = BrokerAddressFamily.V4,
            // Wait for all in-sync replicas, and let the broker drop duplicates caused by producer retries.
            Acks = Acks.All,
            EnableIdempotence = true,
            // Give up after 10s (default is 5 minutes) so the failure is recorded on the row.
            MessageTimeoutMs = 10_000
        };

        // Registered through a factory so the container disposes the producer on shutdown.
        services.AddSingleton<IProducer<string, string>>(_ => new ProducerBuilder<string, string>(config).Build());
        services.AddScoped<IOutboxStore>(sp => new EfOutboxStore(sp.GetRequiredService<TContext>()));
        services.AddHostedService<OutboxPublisher>();
        return services;
    }
}
