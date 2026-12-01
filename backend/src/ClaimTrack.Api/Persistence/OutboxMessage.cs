namespace ClaimTrack.Api.Persistence;

/// <summary>
/// A claim event waiting to be published to Kafka (transactional outbox, see docs/events.md).
/// Rows are written in the SAME transaction as the claim change, then a background
/// publisher sends unsent rows to Kafka and stamps <see cref="SentAt"/>.
/// Table: claims.outbox_messages
/// </summary>
public class OutboxMessage
{
    public Guid Id { get; set; }                  // = the event's EventId
    public Guid ClaimId { get; set; }             // Kafka message key
    public string EventType { get; set; } = "";
    public string Payload { get; set; } = "";     // full ClaimEventEnvelope as JSON (jsonb)
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }   // null = not yet published
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}
