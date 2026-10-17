using Dgp.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Dgp.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<LabFacility> Facilities => Set<LabFacility>();
    public DbSet<FacilityReadinessLog> FacilityReadinessLogs => Set<FacilityReadinessLog>();
    public DbSet<Asset> Assets => Set<Asset>();
    public DbSet<MaintenanceRecord> MaintenanceRecords => Set<MaintenanceRecord>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketUpdate> TicketUpdates => Set<TicketUpdate>();
    public DbSet<TicketAttachment> TicketAttachments => Set<TicketAttachment>();
    public DbSet<TicketFeedback> TicketFeedback => Set<TicketFeedback>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingHistory> BookingHistory => Set<BookingHistory>();
    public DbSet<KnowledgeArticle> KnowledgeArticles => Set<KnowledgeArticle>();
    public DbSet<ChatbotSession> ChatbotSessions => Set<ChatbotSession>();
    public DbSet<ChatbotMessage> ChatbotMessages => Set<ChatbotMessage>();
    public DbSet<QrCode> QrCodes => Set<QrCode>();
    public DbSet<QrScanLog> QrScanLogs => Set<QrScanLog>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // Store enums as readable text so the database stays self-explanatory for reporting.
        builder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(32);

        // PostgreSQL timestamptz already round-trips UTC. SQLite stores text without a zone,
        // so mark values read back as UTC to keep API output consistent across providers.
        if (Database.IsSqlite())
        {
            builder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
            builder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
        }
    }

    private class UtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(x => x.Username).IsUnique();
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Username).HasMaxLength(64);
            e.Property(x => x.FullName).HasMaxLength(128);
            e.Property(x => x.Email).HasMaxLength(256);
        });

        b.Entity<LabFacility>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(32);
            e.Property(x => x.Name).HasMaxLength(128);
            e.HasOne(x => x.ReadinessUpdatedBy).WithMany().HasForeignKey(x => x.ReadinessUpdatedById).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<Asset>(e =>
        {
            e.HasIndex(x => x.Tag).IsUnique();
            e.Property(x => x.Tag).HasMaxLength(32);
            e.HasOne(x => x.Facility).WithMany(f => f.Assets).HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Ticket>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.CreatedAt);
            e.Property(x => x.Number).HasMaxLength(32);
            e.Property(x => x.Title).HasMaxLength(200);
            e.HasOne(x => x.Requester).WithMany().HasForeignKey(x => x.RequesterId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Assignee).WithMany().HasForeignKey(x => x.AssigneeId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Facility).WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ChatbotSession).WithMany().HasForeignKey(x => x.ChatbotSessionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Feedback).WithOne(f => f.Ticket).HasForeignKey<TicketFeedback>(f => f.TicketId);
        });

        b.Entity<TicketUpdate>(e =>
        {
            e.HasOne(x => x.Ticket).WithMany(t => t.Updates).HasForeignKey(x => x.TicketId);
            e.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<TicketAttachment>(e =>
        {
            e.HasOne(x => x.Ticket).WithMany(t => t.Attachments).HasForeignKey(x => x.TicketId);
            e.Property(x => x.OriginalFileName).HasMaxLength(255);
            e.Property(x => x.StoredFileName).HasMaxLength(64);
            e.Property(x => x.ContentType).HasMaxLength(100);
        });

        b.Entity<Booking>(e =>
        {
            e.HasIndex(x => x.Number).IsUnique();
            e.HasIndex(x => new { x.FacilityId, x.StartAt, x.EndAt });
            e.Property(x => x.Number).HasMaxLength(32);
            e.HasOne(x => x.Facility).WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Requester).WithMany().HasForeignKey(x => x.RequesterId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.DecidedBy).WithMany().HasForeignKey(x => x.DecidedById).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<BookingHistory>(e =>
        {
            e.HasOne(x => x.Booking).WithMany(x => x.History).HasForeignKey(x => x.BookingId);
            e.HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<MaintenanceRecord>(e =>
        {
            e.HasOne(x => x.Asset).WithMany(a => a.Maintenance).HasForeignKey(x => x.AssetId);
            e.HasOne(x => x.PerformedBy).WithMany().HasForeignKey(x => x.PerformedById).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<FacilityReadinessLog>(e =>
        {
            e.HasOne(x => x.Facility).WithMany().HasForeignKey(x => x.FacilityId);
            e.HasOne(x => x.ChangedBy).WithMany().HasForeignKey(x => x.ChangedById).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<KnowledgeArticle>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(200);
            e.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ChatbotSession>(e =>
        {
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ChatbotMessage>(e =>
        {
            e.HasOne(x => x.Session).WithMany(s => s.Messages).HasForeignKey(x => x.SessionId);
        });

        b.Entity<QrCode>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(64);
            e.HasOne(x => x.Asset).WithMany().HasForeignKey(x => x.AssetId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Facility).WithMany().HasForeignKey(x => x.FacilityId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<QrScanLog>(e =>
        {
            e.HasOne(x => x.QrCode).WithMany().HasForeignKey(x => x.QrCodeId);
        });

        b.Entity<Notification>(e => e.HasIndex(x => new { x.UserId, x.IsRead }));
        b.Entity<AuditLog>(e => e.HasIndex(x => x.CreatedAt));
    }
}
