namespace ClaimTrack.Domain;

/// <summary>Append-only audit trail entry: who did what to a claim, and when.</summary>
public class ClaimEvent
{
    public Guid Id { get; private set; }
    public Guid ClaimId { get; private set; }
    public string Type { get; private set; } = "";
    public Guid ActorId { get; private set; }
    public DateTimeOffset OccurredAt { get; private set; }
    public string Detail { get; private set; } = "";

    private ClaimEvent() { } // EF

    internal ClaimEvent(Guid id, Guid claimId, string type, Guid actorId, DateTimeOffset occurredAt, string detail)
    {
        Id = id;
        ClaimId = claimId;
        Type = type;
        ActorId = actorId;
        OccurredAt = occurredAt;
        Detail = detail;
    }
}
