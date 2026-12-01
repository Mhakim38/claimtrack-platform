using System.Text.Json;

namespace ClaimTrack.Contracts;

/// <summary>
/// Kafka topic and event type names shared by the producer (Api) and consumers (Worker).
/// See docs/events.md for the contract.
/// </summary>
public static class ClaimTopics
{
    public const string ClaimEvents = "claims.events";
}

public static class ClaimEventTypes
{
    public const string ClaimSubmitted = nameof(ClaimSubmitted);
    public const string ClaimAssigned = nameof(ClaimAssigned);
    public const string ReserveSet = nameof(ReserveSet);
    public const string InformationRequested = nameof(InformationRequested);
    public const string InformationProvided = nameof(InformationProvided);
    public const string ClaimApproved = nameof(ClaimApproved);
    public const string ClaimSettled = nameof(ClaimSettled);
    public const string ClaimRejected = nameof(ClaimRejected);
}

/// <summary>
/// The envelope of every message on <see cref="ClaimTopics.ClaimEvents"/>. The message key is <c>ClaimId</c>.
/// <c>Data</c> holds the event-specific payload (one of the records below).
/// </summary>
public sealed record ClaimEventEnvelope(
    Guid EventId,
    string EventType,
    DateTimeOffset OccurredAt,
    Guid ClaimId,
    string ClaimNumber,
    Guid ClaimantId,
    int Sequence,
    JsonElement Data);

public sealed record ClaimSubmittedData(string Market, string Type, string Currency, decimal EstimatedLoss);
public sealed record ClaimAssignedData(Guid OfficerId);
public sealed record ReserveSetData(decimal Amount, string Currency);
public sealed record InformationRequestedData(Guid RequestId, string Question);
public sealed record InformationProvidedData(Guid RequestId);
public sealed record ClaimApprovedData(decimal Amount, string Currency);
public sealed record ClaimSettledData(decimal Amount, string Currency);
public sealed record ClaimRejectedData(string Reason);

public static class ClaimEventJson
{
    /// <summary>camelCase JSON, matching docs/events.md.</summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}
