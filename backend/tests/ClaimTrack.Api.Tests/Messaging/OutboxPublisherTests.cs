using ClaimTrack.Api.Messaging;
using ClaimTrack.Api.Persistence;
using ClaimTrack.Contracts;
using Confluent.Kafka;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace ClaimTrack.Api.Tests.Messaging;

public class OutboxPublisherTests
{
    private readonly IProducer<string, string> _producer = Substitute.For<IProducer<string, string>>();
    private readonly List<string> _produced = [];

    [Fact]
    public async Task Sends_rows_in_order_keyed_by_claim_and_marks_each_sent()
    {
        var store = new FakeStore(polls: 1, Row("first"), Row("second"));
        ProducerAccepts(_ => true);

        await RunAsync(store);

        Assert.Equal(["first", "second"], _produced);
        Assert.All(store.Rows, row => Assert.NotNull(row.SentAt));
        await _producer.Received(1).ProduceAsync(
            ClaimTopics.ClaimEvents,
            Arg.Is<Message<string, string>>(m => m.Key == store.Rows[0].ClaimId.ToString() && m.Value == "first"),
            Arg.Any<CancellationToken>());
        // Saved after every message, not once per batch.
        Assert.Equal([1, 2], store.SentCountAtEachSave);
    }

    [Fact]
    public async Task Stops_the_batch_at_the_first_failure()
    {
        var store = new FakeStore(polls: 1, Row("first"), Row("second"), Row("third"));
        ProducerAccepts(value => value != "second");

        await RunAsync(store);

        var (first, second, third) = (store.Rows[0], store.Rows[1], store.Rows[2]);
        Assert.Equal(["first", "second"], _produced);

        Assert.NotNull(first.SentAt);
        Assert.Equal(0, first.Attempts);

        Assert.Null(second.SentAt);
        Assert.Equal(1, second.Attempts);
        Assert.False(string.IsNullOrEmpty(second.LastError));

        Assert.Null(third.SentAt);
        Assert.Equal(0, third.Attempts);
    }

    [Fact]
    public async Task Retries_the_failed_row_before_any_later_one()
    {
        var store = new FakeStore(polls: 2, Row("first"), Row("second"));
        var failures = 1;
        ProducerAccepts(value => value != "first" || failures-- <= 0);

        await RunAsync(store);

        Assert.Equal(["first", "first", "second"], _produced);
        Assert.All(store.Rows, row => Assert.NotNull(row.SentAt));
        Assert.Equal(1, store.Rows[0].Attempts);
        Assert.Null(store.Rows[0].LastError);
    }

    private static OutboxMessage Row(string payload) =>
        new() { Id = Guid.NewGuid(), ClaimId = Guid.NewGuid(), Payload = payload };

    private void ProducerAccepts(Func<string, bool> accepts) =>
        _producer
            .ProduceAsync(Arg.Any<string>(), Arg.Any<Message<string, string>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var value = call.Arg<Message<string, string>>().Value;
                _produced.Add(value);

                return accepts(value)
                    ? Task.FromResult(new DeliveryResult<string, string>())
                    : Task.FromException<DeliveryResult<string, string>>(
                        new KafkaException(new Error(ErrorCode.Local_MsgTimedOut)));
            });

    /// <summary>Runs the real background service until it has finished the store's polls.</summary>
    private async Task RunAsync(FakeStore store)
    {
        await using var services = new ServiceCollection()
            .AddScoped<IOutboxStore>(_ => store)
            .BuildServiceProvider();
        using var publisher = new OutboxPublisher(
            services.GetRequiredService<IServiceScopeFactory>(),
            _producer,
            NullLogger<OutboxPublisher>.Instance);

        await publisher.StartAsync(CancellationToken.None);
        await store.Finished.WaitAsync(TimeSpan.FromSeconds(10));
        await publisher.StopAsync(CancellationToken.None);
    }

    /// <summary>
    /// Returns the unsent rows for a set number of polls. The following poll returns nothing
    /// and signals that the earlier ones are complete.
    /// </summary>
    private sealed class FakeStore(int polls, params OutboxMessage[] rows) : IOutboxStore
    {
        private readonly TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _polled;

        public OutboxMessage[] Rows => rows;
        public List<int> SentCountAtEachSave { get; } = [];
        public Task Finished => _finished.Task;

        public Task<List<OutboxMessage>> GetPendingAsync(int batchSize, CancellationToken ct)
        {
            if (++_polled <= polls)
                return Task.FromResult(rows.Where(r => r.SentAt is null).Take(batchSize).ToList());

            _finished.TrySetResult();
            return Task.FromResult(new List<OutboxMessage>());
        }

        public Task SaveChangesAsync(CancellationToken ct)
        {
            SentCountAtEachSave.Add(rows.Count(r => r.SentAt is not null));
            return Task.CompletedTask;
        }
    }
}
