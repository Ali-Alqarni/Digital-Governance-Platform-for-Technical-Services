namespace Dgp.Api.Domain;

// Entities follow the ERD in the GP1 report (Figure 4.2), including the four entities added
// after the examiner's feedback: KnowledgeArticle, ChatbotSession, QRCode and TicketAttachment.
// All timestamps are stored in UTC.

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public string? Department { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class LabFacility
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Building { get; set; } = "";
    public string Room { get; set; } = "";
    public FacilityType Type { get; set; }
    public int Capacity { get; set; }
    public bool IsBookable { get; set; } = true;
    public ReadinessStatus Readiness { get; set; } = ReadinessStatus.Ready;
    public string? ReadinessNote { get; set; }
    public DateTime ReadinessUpdatedAt { get; set; } = DateTime.UtcNow;
    public int? ReadinessUpdatedById { get; set; }
    public User? ReadinessUpdatedBy { get; set; }

    public List<Asset> Assets { get; set; } = [];
}

public class FacilityReadinessLog
{
    public int Id { get; set; }
    public int FacilityId { get; set; }
    public LabFacility Facility { get; set; } = null!;
    public ReadinessStatus FromStatus { get; set; }
    public ReadinessStatus ToStatus { get; set; }
    public string? Note { get; set; }
    public int ChangedById { get; set; }
    public User ChangedBy { get; set; } = null!;
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

public class Asset
{
    public int Id { get; set; }
    public string Tag { get; set; } = "";
    public string Name { get; set; } = "";
    public TicketCategory Category { get; set; }
    public string? SerialNumber { get; set; }
    public int FacilityId { get; set; }
    public LabFacility Facility { get; set; } = null!;
    public ReadinessStatus Readiness { get; set; } = ReadinessStatus.Ready;
    public DateTime? InstalledAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<MaintenanceRecord> Maintenance { get; set; } = [];
}

public class MaintenanceRecord
{
    public int Id { get; set; }
    public int AssetId { get; set; }
    public Asset Asset { get; set; } = null!;
    public int? TicketId { get; set; }
    public string Description { get; set; } = "";
    public int PerformedById { get; set; }
    public User PerformedBy { get; set; } = null!;
    public DateTime PerformedAt { get; set; } = DateTime.UtcNow;
}

public class Ticket
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public TicketCategory Category { get; set; }
    public TicketPriority Priority { get; set; }
    public TicketStatus Status { get; set; } = TicketStatus.New;

    public int RequesterId { get; set; }
    public User Requester { get; set; } = null!;
    public int? AssigneeId { get; set; }
    public User? Assignee { get; set; }

    public int? FacilityId { get; set; }
    public LabFacility? Facility { get; set; }
    /// <summary>Asset identified manually or by QR scan (qr_asset_id in the ERD).</summary>
    public int? AssetId { get; set; }
    public Asset? Asset { get; set; }
    public bool AssetIdentifiedByQr { get; set; }
    /// <summary>Chatbot session that escalated into this ticket (chatbot_session_id in the ERD).</summary>
    public Guid? ChatbotSessionId { get; set; }
    public ChatbotSession? ChatbotSession { get; set; }
    /// <summary>Set when the ticket was opened automatically to prepare an approved booking.</summary>
    public int? BookingId { get; set; }

    public string? ResolutionSummary { get; set; }
    public int ReopenCount { get; set; }
    public bool KnowledgeCandidate { get; set; }

    // Lifecycle timestamps used for SLA and KPI computation (report 2.1.2).
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? AssignedAt { get; set; }
    public DateTime? FirstResponseAt { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public DateTime ResponseDueAt { get; set; }
    public DateTime ResolutionDueAt { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<TicketUpdate> Updates { get; set; } = [];
    public List<TicketAttachment> Attachments { get; set; } = [];
    public TicketFeedback? Feedback { get; set; }
}

public class TicketUpdate
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;
    public TicketUpdateType Type { get; set; }
    public TicketStatus? FromStatus { get; set; }
    public TicketStatus? ToStatus { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class TicketAttachment
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public string OriginalFileName { get; set; } = "";
    public string StoredFileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public int UploadedById { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}

public class TicketFeedback
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Booking
{
    public int Id { get; set; }
    public string Number { get; set; } = "";
    public int FacilityId { get; set; }
    public LabFacility Facility { get; set; } = null!;
    public int RequesterId { get; set; }
    public User Requester { get; set; } = null!;
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public string Purpose { get; set; } = "";
    public string? SpecialRequirements { get; set; }
    public int? Attendees { get; set; }
    public BookingStatus Status { get; set; } = BookingStatus.Requested;
    public int? DecidedById { get; set; }
    public User? DecidedBy { get; set; }
    public string? DecisionReason { get; set; }
    public DateTime? DecidedAt { get; set; }
    public int? PreparationTicketId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<BookingHistory> History { get; set; } = [];
}

public class BookingHistory
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;
    public int ActorId { get; set; }
    public User Actor { get; set; } = null!;
    public string Action { get; set; } = "";
    public string? Details { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class KnowledgeArticle
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    /// <summary>Comma-separated symptom keywords used for retrieval.</summary>
    public string SymptomKeywords { get; set; } = "";
    /// <summary>Resolution steps, one per line.</summary>
    public string Steps { get; set; } = "";
    public TicketCategory Category { get; set; }
    public int AuthorId { get; set; }
    public User Author { get; set; } = null!;
    public int Version { get; set; } = 1;
    public bool IsRetired { get; set; }
    public int? SourceTicketId { get; set; }
    public int HelpfulCount { get; set; }
    public int NotHelpfulCount { get; set; }
    public DateTime LastReviewedAt { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class ChatbotSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public TicketCategory? Category { get; set; }
    public int? FacilityId { get; set; }
    public int? AssetId { get; set; }
    public ChatbotOutcome Outcome { get; set; } = ChatbotOutcome.Open;
    /// <summary>Article currently being suggested; credited when the session is resolved.</summary>
    public int? CurrentArticleId { get; set; }
    /// <summary>Comma-separated ids of articles already suggested in this session.</summary>
    public string TriedArticleIds { get; set; } = "";
    /// <summary>JSON snapshot of the pre-filled ticket created at escalation.</summary>
    public string? EscalationContextJson { get; set; }
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAt { get; set; }

    public List<ChatbotMessage> Messages { get; set; } = [];
}

public class ChatbotMessage
{
    public int Id { get; set; }
    public Guid SessionId { get; set; }
    public ChatbotSession Session { get; set; } = null!;
    public ChatSender Sender { get; set; }
    public string Content { get; set; } = "";
    public int? ArticleId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class QrCode
{
    public int Id { get; set; }
    /// <summary>Opaque token printed on the label; never the raw database id.</summary>
    public string Code { get; set; } = "";
    public QrEntityType EntityType { get; set; }
    public int? AssetId { get; set; }
    public Asset? Asset { get; set; }
    public int? FacilityId { get; set; }
    public LabFacility? Facility { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class QrScanLog
{
    public int Id { get; set; }
    public int QrCodeId { get; set; }
    public QrCode QrCode { get; set; } = null!;
    public int UserId { get; set; }
    public DateTime ScannedAt { get; set; } = DateTime.UtcNow;
}

public class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? Link { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Append-only log of key actions (NFR2 Auditability).</summary>
public class AuditLog
{
    public long Id { get; set; }
    public int? ActorId { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string? EntityId { get; set; }
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
