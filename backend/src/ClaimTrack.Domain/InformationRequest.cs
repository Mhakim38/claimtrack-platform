namespace ClaimTrack.Domain;

/// <summary>A question from the assigned officer that the claimant answers. Changed only through <see cref="Claim"/>.</summary>
public class InformationRequest
{
    public Guid Id { get; private set; }
    public Guid ClaimId { get; private set; }
    public string Question { get; private set; } = "";
    public Guid AskedBy { get; private set; }
    public DateTimeOffset AskedAt { get; private set; }
    public string? Response { get; private set; }
    public DateTimeOffset? RespondedAt { get; private set; }
    public InformationRequestStatus Status { get; private set; }

    private InformationRequest() { } // EF

    internal InformationRequest(Guid id, Guid claimId, string question, Guid askedBy, DateTimeOffset askedAt)
    {
        Id = id;
        ClaimId = claimId;
        Question = question;
        AskedBy = askedBy;
        AskedAt = askedAt;
        Status = InformationRequestStatus.Open;
    }

    internal void Answer(string response, DateTimeOffset now)
    {
        Response = response;
        RespondedAt = now;
        Status = InformationRequestStatus.Answered;
    }
}
