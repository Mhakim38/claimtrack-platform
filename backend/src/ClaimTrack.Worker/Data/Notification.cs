namespace ClaimTrack.Worker.Data;

/// <summary>A message to a claimant. Table: notifications.notifications</summary>
public class Notification
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid ClaimId { get; set; }
    public string Message { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public bool Read { get; set; }
}

/// <summary>An event that has already been handled. Table: notifications.processed_events</summary>
public class ProcessedEvent
{
    public Guid EventId { get; set; }
    public DateTimeOffset ProcessedAt { get; set; }
}
