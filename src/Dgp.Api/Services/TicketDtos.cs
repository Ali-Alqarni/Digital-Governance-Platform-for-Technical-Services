using System.ComponentModel.DataAnnotations;
using Dgp.Api.Domain;

namespace Dgp.Api.Services;

public class CreateTicketRequest
{
    [Required, StringLength(200, MinimumLength = 5)]
    public string Title { get; set; } = "";

    [Required, StringLength(5000, MinimumLength = 10)]
    public string Description { get; set; } = "";

    [Required] public TicketCategory? Category { get; set; }
    [Required] public TicketPriority? Priority { get; set; }

    public int? FacilityId { get; set; }
    public int? AssetId { get; set; }
    /// <summary>Code (or label URL) scanned from a QR label; fills asset and facility automatically (FR29).</summary>
    public string? QrCode { get; set; }
    /// <summary>Chatbot session that escalated into this ticket (FR28).</summary>
    public Guid? ChatbotSessionId { get; set; }
}

public class TicketQuery
{
    public TicketStatus? Status { get; set; }
    public TicketCategory? Category { get; set; }
    public TicketPriority? Priority { get; set; }
    public int? FacilityId { get; set; }
    public int? AssigneeId { get; set; }
    /// <summary>Technical staff only: limit to tickets assigned to me.</summary>
    public bool Mine { get; set; }
    /// <summary>Exclude Resolved and Closed tickets.</summary>
    public bool OpenOnly { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class AssignTicketRequest
{
    [Required] public int? AssigneeId { get; set; }
    [StringLength(1000)] public string? Note { get; set; }
}

public class ChangeStatusRequest
{
    [Required] public TicketStatus? Status { get; set; }
    [StringLength(2000)] public string? Note { get; set; }
    [StringLength(4000)] public string? ResolutionSummary { get; set; }
}

public class AddNoteRequest
{
    [Required, StringLength(2000, MinimumLength = 1)]
    public string Note { get; set; } = "";
}

public class ReopenRequest
{
    [Required, StringLength(1000, MinimumLength = 5)]
    public string Reason { get; set; } = "";
}

public class FeedbackRequest
{
    [Range(1, 5)] public int Rating { get; set; }
    [StringLength(1000)] public string? Comment { get; set; }
}

public record PersonRef(int Id, string FullName);
public record PlaceRef(int Id, string Code, string Name);
public record AssetRef(int Id, string Tag, string Name);

public record TicketSummaryDto(
    int Id, string Number, string Title, string Category, string Priority, string Status,
    PersonRef Requester, PersonRef? Assignee, PlaceRef? Facility, AssetRef? Asset,
    string Sla, DateTime CreatedAt, DateTime UpdatedAt, DateTime ResolutionDueAt, int AttachmentCount);

public record TicketUpdateDto(int Id, string Type, string? FromStatus, string? ToStatus, string? Note, PersonRef Author, DateTime CreatedAt);

public record AttachmentDto(int Id, string FileName, string ContentType, long SizeBytes, bool IsImage, DateTime UploadedAt);

public record FeedbackDto(int Rating, string? Comment, DateTime CreatedAt);

public record ChatLineDto(string Sender, string Content, DateTime CreatedAt);

public record TicketDetailDto(
    TicketSummaryDto Summary, string Description, string? ResolutionSummary, int ReopenCount,
    bool AssetIdentifiedByQr, bool KnowledgeCandidate, int? BookingId,
    DateTime? AssignedAt, DateTime? FirstResponseAt, DateTime? ResolvedAt, DateTime? ClosedAt, DateTime ResponseDueAt,
    IReadOnlyList<TicketUpdateDto> Updates, IReadOnlyList<AttachmentDto> Attachments, FeedbackDto? Feedback,
    IReadOnlyList<ChatLineDto>? ChatTranscript, IReadOnlyList<string> AllowedTransitions);
