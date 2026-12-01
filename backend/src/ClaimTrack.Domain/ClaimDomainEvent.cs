namespace ClaimTrack.Domain;

/// <summary>
/// Something that happened to a claim and still has to be published. The persistence layer turns each one
/// into an outbox row in the same transaction as the claim change. <c>Data</c> is one of the payload records
/// in ClaimTrack.Contracts, so the shape on Kafka is defined in exactly one place.
/// </summary>
public sealed record ClaimDomainEvent(Guid EventId, string EventType, DateTimeOffset OccurredAt, int Sequence, object Data);
