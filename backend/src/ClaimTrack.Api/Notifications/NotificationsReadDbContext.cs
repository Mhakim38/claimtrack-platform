using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Notifications;

public class NotificationRow
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid ClaimId { get; set; }
    public string Message { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public bool Read { get; set; }
}

/// <summary>
/// Read-only view of notifications.notifications. The Worker owns that schema and its
/// migrations (ADR-001), so this context has no migrations and never saves.
/// </summary>
public class NotificationsReadDbContext(DbContextOptions<NotificationsReadDbContext> options) : DbContext(options)
{
    public DbSet<NotificationRow> Notifications => Set<NotificationRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NotificationRow>(e =>
        {
            e.ToTable("notifications", "notifications");
            e.Property(n => n.Id).HasColumnName("id");
            e.Property(n => n.UserId).HasColumnName("user_id");
            e.Property(n => n.ClaimId).HasColumnName("claim_id");
            e.Property(n => n.Message).HasColumnName("message");
            e.Property(n => n.CreatedAt).HasColumnName("created_at");
            e.Property(n => n.Read).HasColumnName("read");
        });
    }
}
