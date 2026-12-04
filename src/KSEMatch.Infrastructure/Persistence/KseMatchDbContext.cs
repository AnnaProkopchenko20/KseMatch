using KSEMatch.Application.Models;
using Microsoft.EntityFrameworkCore;

namespace KSEMatch.Infrastructure.Persistence;

public sealed class KseMatchDbContext(DbContextOptions<KseMatchDbContext> options) : DbContext(options)
{
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<CommunityEvent> Events => Set<CommunityEvent>();
    public DbSet<EventInterest> Interests => Set<EventInterest>();
    public DbSet<EventCheckIn> CheckIns => Set<EventCheckIn>();
    public DbSet<UsageEvent> UsageEvents => Set<UsageEvent>();
    public DbSet<StoredProtectionKey> ProtectionKeys => Set<StoredProtectionKey>();
    public DbSet<AnalyticsDeletionRequest> AnalyticsDeletionRequests => Set<AnalyticsDeletionRequest>();
    public DbSet<FeedbackPromptState> FeedbackPromptStates => Set<FeedbackPromptState>();
    public DbSet<EventPoster> EventPosters => Set<EventPoster>();
    internal DbSet<EventInterestEmail> EventInterestEmails => Set<EventInterestEmail>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("ksematch");
        model.Entity<UserAccount>(b =>
        {
            b.ToTable("Users"); b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.GoogleIssuer, x.GoogleSubject }).IsUnique();
            b.HasIndex(x => new { x.SlackTeamId, x.VerifiedSlackMemberId }).IsUnique();
            b.Property(x => x.SlackTeamId).HasMaxLength(32);
            b.Property(x => x.VerifiedSlackMemberId).HasMaxLength(32);
            b.Property(x => x.GoogleIssuer).HasMaxLength(255);
            b.Property(x => x.GoogleSubject).HasMaxLength(255);
            b.Property(x => x.DisplayName).HasMaxLength(80);
            b.Property(x => x.SlackMemberId).HasMaxLength(32);
            b.Property(x => x.InterestNotificationEmail).HasMaxLength(254);
        });
        model.Entity<EventInterestEmail>(b =>
        {
            b.ToTable("EventInterestEmails");
            b.HasKey(x => new { x.RecipientId, x.EventId });
            b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.RecipientId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<CommunityEvent>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => x.CreatedAt).HasFilter("\"AttemptedAt\" IS NULL");
        });
        model.Entity<CommunityEvent>(b =>
        {
            b.ToTable("Events"); b.HasKey(x => x.Id);
            b.Property(x => x.Title).HasMaxLength(200);
            b.Property(x => x.Description).HasMaxLength(8000);
            b.Property(x => x.Location).HasMaxLength(300);
            b.Property(x => x.SourceUrl).HasMaxLength(2000);
            b.Property(x => x.ImagePath).HasMaxLength(300);
            b.HasIndex(x => new { x.IsPublished, x.StartsAt });
            b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.CreatorId).OnDelete(DeleteBehavior.Cascade);
            b.ToTable(t => t.HasCheckConstraint("event_time_order", "\"EndsAt\" >= \"StartsAt\""));
        });
        model.Entity<EventInterest>(b =>
        {
            b.ToTable("Interests"); b.HasKey(x => new { x.UserId, x.EventId });
            b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<CommunityEvent>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.EventId, x.IsActive });
        });
        model.Entity<EventPoster>(b =>
        {
            b.ToTable("EventPosters"); b.HasKey(x => x.EventId);
            b.HasOne<CommunityEvent>().WithOne().HasForeignKey<EventPoster>(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
            b.Property(x => x.ContentType).HasMaxLength(30);
            b.ToTable(t => t.HasCheckConstraint("poster_storage_limit", "octet_length(\"Content\") <= 2097152 AND \"ContentType\" = 'image/webp'"));
        });
        model.Entity<EventCheckIn>(b =>
        {
            b.ToTable("CheckIns"); b.HasKey(x => new { x.UserId, x.EventId });
            b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<CommunityEvent>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
            b.Property(x => x.ImprovementComment).HasMaxLength(1000);
            b.ToTable(t =>
            {
                t.HasCheckConstraint("feedback_attendance_outcome", "\"AttendanceOutcome\" BETWEEN 1 AND 4");
                t.HasCheckConstraint("feedback_experience_rating", "\"ExperienceRating\" BETWEEN 1 AND 5");
                t.HasCheckConstraint("feedback_helpfulness_rating", "\"HelpfulnessRating\" BETWEEN 1 AND 5");
                t.HasCheckConstraint("feedback_revision", "\"FeedbackRevision\" >= 0");
            });
        });
        model.Entity<FeedbackPromptState>(b =>
        {
            b.ToTable("FeedbackPromptStates"); b.HasKey(x => new { x.UserId, x.EventId });
            b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<CommunityEvent>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
        });
        model.Entity<UsageEvent>(b =>
        {
            b.ToTable("UsageEvents"); b.HasKey(x => x.Id);
            b.Property(x => x.Action).HasMaxLength(40);
            b.HasOne<UserAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<CommunityEvent>().WithMany().HasForeignKey(x => x.EventId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.Action, x.OccurredAt });
            b.HasIndex(x => new { x.UserId, x.EventId, x.Action });
        });
        model.Entity<StoredProtectionKey>(b =>
        {
            b.ToTable("DataProtectionKeys"); b.HasKey(x => x.Id);
            b.Property(x => x.FriendlyName).HasMaxLength(200);
        });
        model.Entity<AnalyticsDeletionRequest>(b =>
        {
            b.ToTable("AnalyticsDeletionRequests"); b.HasKey(x => x.UserId);
            b.HasIndex(x => x.RequestedAt);
        });
    }
}

public sealed class AnalyticsDeletionRequest
{
    public Guid UserId { get; set; }
    public DateTimeOffset RequestedAt { get; set; }
}

public sealed class StoredProtectionKey
{
    public int Id { get; set; }
    public string FriendlyName { get; set; } = "";
    public string Xml { get; set; } = "";
}
