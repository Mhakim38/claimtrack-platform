using System.Text.Json;
using ClaimTrack.Contracts;
using ClaimTrack.Worker.Data;
using ClaimTrack.Worker.Messaging;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ClaimTrack.Worker.Tests;

/// <summary>
/// Uses SQLite in memory: unlike EF's InMemory provider it enforces the primary key and runs
/// SaveChanges in a real transaction, which is what idempotency relies on.
/// </summary>
public sealed class ClaimEventHandlerTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public ClaimEventHandlerTests()
    {
        // The in-memory database lives as long as this connection is open.
        _connection.Open();
        using var db = NewDbContext();
        db.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private NotificationsDbContext NewDbContext() => new(
        new DbContextOptionsBuilder<NotificationsDbContext>().UseSqlite(_connection).Options);

    // A new DbContext per message, as the consumer does.
    private async Task HandleAsync(string? json)
    {
        await using var db = NewDbContext();
        await new ClaimEventHandler(db, NullLogger<ClaimEventHandler>.Instance)
            .HandleAsync(json, CancellationToken.None);
    }

    private static ClaimEventEnvelope Approved() =>
        TestEvents.Envelope(ClaimEventTypes.ClaimApproved, new ClaimApprovedData(4500m, "MYR"));

    [Fact]
    public async Task New_event_writes_a_notification_and_records_the_event()
    {
        var envelope = Approved();

        await HandleAsync(TestEvents.Json(envelope));

        await using var db = NewDbContext();
        var notification = Assert.Single(db.Notifications);
        Assert.Equal(envelope.ClaimantId, notification.UserId);
        Assert.Equal(envelope.ClaimId, notification.ClaimId);
        Assert.False(notification.Read);
        Assert.Equal(envelope.EventId, Assert.Single(db.ProcessedEvents).EventId);
    }

    [Fact]
    public async Task Redelivered_event_is_handled_only_once()
    {
        var json = TestEvents.Json(Approved());

        await HandleAsync(json);
        await HandleAsync(json);

        await using var db = NewDbContext();
        Assert.Single(db.Notifications);
        Assert.Single(db.ProcessedEvents);
    }

    [Fact]
    public async Task Reserve_change_is_recorded_without_a_notification()
    {
        var json = TestEvents.Json(
            TestEvents.Envelope(ClaimEventTypes.ReserveSet, new ReserveSetData(3000m, "MYR")));

        await HandleAsync(json);
        await HandleAsync(json);

        await using var db = NewDbContext();
        Assert.Empty(db.Notifications);
        Assert.Single(db.ProcessedEvents);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("{}")]
    public async Task Unreadable_message_is_rejected_and_nothing_is_saved(string json)
    {
        await Assert.ThrowsAnyAsync<JsonException>(() => HandleAsync(json));

        await AssertNothingSaved();
    }

    [Fact]
    public async Task Message_without_a_value_is_rejected_and_nothing_is_saved()
    {
        await Assert.ThrowsAsync<JsonException>(() => HandleAsync(null));

        await AssertNothingSaved();
    }

    // Postgres cannot store NUL in text, so retrying such a message would block its partition.
    // SQLite would accept it, so this checks that the handler rejects it itself.
    [Fact]
    public async Task Message_containing_a_nul_character_is_rejected_and_nothing_is_saved()
    {
        var envelope = TestEvents.Envelope(ClaimEventTypes.ClaimRejected, new ClaimRejectedData("a\0b"));

        await Assert.ThrowsAsync<JsonException>(() => HandleAsync(TestEvents.Json(envelope)));

        await AssertNothingSaved();
    }

    // Includes events whose payload is never read to build the message.
    [Theory]
    [InlineData(ClaimEventTypes.ClaimApproved)]
    [InlineData(ClaimEventTypes.ClaimSubmitted)]
    [InlineData(ClaimEventTypes.ReserveSet)]
    public async Task Null_data_is_rejected_and_nothing_is_saved(string eventType)
    {
        var envelope = Approved() with
        {
            EventType = eventType,
            Data = JsonSerializer.Deserialize<JsonElement>("null")
        };

        await Assert.ThrowsAsync<JsonException>(() => HandleAsync(TestEvents.Json(envelope)));

        await AssertNothingSaved();
    }

    private async Task AssertNothingSaved()
    {
        await using var db = NewDbContext();
        Assert.Empty(db.Notifications);
        Assert.Empty(db.ProcessedEvents);
    }
}
