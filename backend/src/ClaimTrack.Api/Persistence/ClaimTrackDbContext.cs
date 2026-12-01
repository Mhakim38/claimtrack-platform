using System.Text.Json;
using ClaimTrack.Contracts;
using ClaimTrack.Domain;
using Microsoft.EntityFrameworkCore;

namespace ClaimTrack.Api.Persistence;

/// <summary>
/// The Api's database, Postgres schema <c>claims</c> (the Worker owns <c>notifications</c>, see ADR-001).
/// Table and column names are snake_case (UseSnakeCaseNamingConvention in Program.cs).
/// </summary>
public class ClaimTrackDbContext(DbContextOptions<ClaimTrackDbContext> options) : DbContext(options)
{
    public const string Schema = "claims";
    public const string ClaimNumberSequence = "claim_number_seq";

    public DbSet<User> Users => Set<User>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<ClaimEvent> ClaimEvents => Set<ClaimEvent>();
    public DbSet<InformationRequest> InformationRequests => Set<InformationRequest>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Enums as readable text, money with 2 decimals.
        builder.Properties<Role>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<Market>().HaveConversion<string>().HaveMaxLength(2);
        builder.Properties<ClaimType>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<ClaimStatus>().HaveConversion<string>().HaveMaxLength(30);
        builder.Properties<InformationRequestStatus>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema(Schema);
        model.HasSequence<long>(ClaimNumberSequence);

        model.Entity<User>(e =>
        {
            e.Property(u => u.Id).ValueGeneratedNever();
            e.Property(u => u.Name).HasMaxLength(200);
        });

        model.Entity<Policy>(e =>
        {
            e.Property(p => p.Id).ValueGeneratedNever();
            e.Property(p => p.PolicyNumber).HasMaxLength(30);
            e.Property(p => p.Currency).HasMaxLength(3);
            e.HasIndex(p => p.PolicyNumber).IsUnique();
            e.HasOne<User>().WithMany().HasForeignKey(p => p.HolderId);
        });

        model.Entity<Claim>(e =>
        {
            // Ids are created in the domain, so EF must INSERT new children rather than assume they exist.
            e.Property(c => c.Id).ValueGeneratedNever();
            e.Property(c => c.ClaimNumber).HasMaxLength(30);
            e.Property(c => c.Currency).HasMaxLength(3);
            e.Property(c => c.IncidentLocation).HasMaxLength(Claim.MaxTextLength);
            e.Property(c => c.Description).HasMaxLength(Claim.MaxTextLength);
            e.Property(c => c.RejectionReason).HasMaxLength(Claim.MaxTextLength);

            // Optimistic concurrency: UPDATE ... WHERE version = <version we loaded>. The domain bumps it.
            e.Property(c => c.Version).IsConcurrencyToken();

            e.HasIndex(c => c.ClaimNumber).IsUnique();
            e.HasIndex(c => c.Status);
            e.HasIndex(c => c.ClaimantId);
            e.HasIndex(c => c.AssignedOfficerId);

            e.HasOne<Policy>().WithMany().HasForeignKey(c => c.PolicyId);
            e.HasOne<User>().WithMany().HasForeignKey(c => c.ClaimantId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<User>().WithMany().HasForeignKey(c => c.AssignedOfficerId).OnDelete(DeleteBehavior.Restrict);

            e.HasMany(c => c.History).WithOne().HasForeignKey(h => h.ClaimId);
            e.HasMany(c => c.InformationRequests).WithOne().HasForeignKey(r => r.ClaimId);

            e.Ignore(c => c.PendingEvents);
            e.Ignore(c => c.IsOpen);
            e.Ignore(c => c.OpenInformationRequest);
        });

        model.Entity<ClaimEvent>(e =>
        {
            e.Property(h => h.Id).ValueGeneratedNever();
            e.Property(h => h.Type).HasMaxLength(50);
            e.Property(h => h.Detail).HasMaxLength(Claim.MaxTextLength + 100);
            e.HasIndex(h => new { h.ClaimId, h.OccurredAt });
        });

        model.Entity<InformationRequest>(e =>
        {
            e.Property(r => r.Id).ValueGeneratedNever();
            e.Property(r => r.Question).HasMaxLength(Claim.MaxTextLength);
            e.Property(r => r.Response).HasMaxLength(Claim.MaxTextLength);
        });

        model.Entity<OutboxMessage>(e =>
        {
            e.ToTable("outbox_messages");
            e.Property(o => o.Id).ValueGeneratedNever();
            e.Property(o => o.EventType).HasMaxLength(50);
            e.Property(o => o.Payload).HasColumnType("jsonb");
            // The publisher only ever looks for unsent rows, oldest first.
            e.HasIndex(o => o.OccurredAt).HasFilter("sent_at IS NULL").HasDatabaseName("ix_outbox_messages_unsent");
        });
    }

    /// <summary>
    /// Saves the changes AND writes every pending domain event as an outbox row, in one SaveChanges,
    /// so one database transaction. A claim change and its event can never disagree.
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var claims = ChangeTracker.Entries<Claim>()
            .Select(e => e.Entity)
            .Where(c => c.PendingEvents.Count > 0)
            .ToList();

        foreach (var claim in claims)
            foreach (var domainEvent in claim.PendingEvents)
                OutboxMessages.Add(ToOutboxMessage(claim, domainEvent));

        var written = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        // Only after a successful commit; if the save throws, the events stay queued with the claim.
        foreach (var claim in claims)
            claim.ClearPendingEvents();

        return written;
    }

    /// <summary>Blocked so no code path can save a claim change without its outbox rows.</summary>
    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new NotSupportedException("Use SaveChangesAsync, which also writes the outbox.");

    private static OutboxMessage ToOutboxMessage(Claim claim, ClaimDomainEvent domainEvent)
    {
        var envelope = new ClaimEventEnvelope(
            domainEvent.EventId,
            domainEvent.EventType,
            domainEvent.OccurredAt,
            claim.Id,
            claim.ClaimNumber,
            claim.ClaimantId,
            domainEvent.Sequence,
            JsonSerializer.SerializeToElement(domainEvent.Data, domainEvent.Data.GetType(), ClaimEventJson.Options));

        return new OutboxMessage
        {
            Id = domainEvent.EventId,
            ClaimId = claim.Id,
            EventType = domainEvent.EventType,
            Payload = JsonSerializer.Serialize(envelope, ClaimEventJson.Options),
            OccurredAt = domainEvent.OccurredAt,
        };
    }
}
