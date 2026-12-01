using System.Text.Json;
using ClaimTrack.Contracts;

namespace ClaimTrack.Worker.Tests;

internal static class TestEvents
{
    public const string ClaimNumber = "CLM-MY-2026-000123";

    public static ClaimEventEnvelope Envelope(string eventType, object data) => new(
        EventId: Guid.NewGuid(),
        EventType: eventType,
        OccurredAt: new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero),
        ClaimId: Guid.NewGuid(),
        ClaimNumber: ClaimNumber,
        ClaimantId: Guid.NewGuid(),
        Sequence: 1,
        // Serialised the same way the producer does it (camelCase).
        Data: JsonSerializer.SerializeToElement(data, ClaimEventJson.Options));

    public static string Json(ClaimEventEnvelope envelope) =>
        JsonSerializer.Serialize(envelope, ClaimEventJson.Options);
}
