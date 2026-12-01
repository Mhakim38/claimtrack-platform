using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Worker.Data;

/// <summary>The Worker owns the "notifications" schema and is its only writer (ADR-001).</summary>
public class NotificationsDbContext(DbContextOptions<NotificationsDbContext> options) : DbContext(options)
{
    public const string Schema = "notifications";

    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ProcessedEvent> ProcessedEvents => Set<ProcessedEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Notification>(e =>
        {
            e.ToTable("notifications");
            e.Property(n => n.Id).HasColumnName("id");
            e.Property(n => n.UserId).HasColumnName("user_id");
            e.Property(n => n.ClaimId).HasColumnName("claim_id");
            e.Property(n => n.Message).HasColumnName("message");
            e.Property(n => n.CreatedAt).HasColumnName("created_at");
            e.Property(n => n.Read).HasColumnName("read");
            e.HasIndex(n => new { n.UserId, n.CreatedAt });
        });

        modelBuilder.Entity<ProcessedEvent>(e =>
        {
            e.ToTable("processed_events");
            // The primary key is what guarantees an event is only ever recorded once.
            e.HasKey(p => p.EventId);
            e.Property(p => p.EventId).HasColumnName("event_id").ValueGeneratedNever();
            e.Property(p => p.ProcessedAt).HasColumnName("processed_at");
        });
    }
}
