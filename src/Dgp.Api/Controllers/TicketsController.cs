using Dgp.Api.Infrastructure;
using Dgp.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dgp.Api.Controllers;

[ApiController]
[Route("api/tickets")]
[Authorize]
public class TicketsController(TicketService tickets, AttachmentStorage storage) : ControllerBase
{
    private Actor Me => Actor.From(User);

    [HttpGet]
    public Task<PagedResult<TicketSummaryDto>> List([FromQuery] TicketQuery query) => tickets.ListAsync(Me, query);

    [HttpGet("{id:int}")]
    public Task<TicketDetailDto> Get(int id) => tickets.GetAsync(Me, id);

    /// <summary>Submit a ticket (FR4–FR7). Optional QR code and chatbot session link the context automatically.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Requesters)]
    public async Task<ActionResult<TicketDetailDto>> Create(CreateTicketRequest req)
    {
        var created = await tickets.CreateAsync(Me, req);
        return CreatedAtAction(nameof(Get), new { id = created.Summary.Id }, created);
    }

    [HttpPost("{id:int}/assign")]
    [Authorize(Roles = Roles.Technical)]
    public Task<TicketDetailDto> Assign(int id, AssignTicketRequest req) => tickets.AssignAsync(Me, id, req);

    [HttpPost("{id:int}/status")]
    [Authorize(Roles = Roles.Technical)]
    public Task<TicketDetailDto> ChangeStatus(int id, ChangeStatusRequest req) => tickets.ChangeStatusAsync(Me, id, req);

    [HttpPost("{id:int}/notes")]
    public Task<TicketDetailDto> AddNote(int id, AddNoteRequest req) => tickets.AddNoteAsync(Me, id, req);

    [HttpPost("{id:int}/knowledge-candidate")]
    [Authorize(Roles = Roles.Technical)]
    public Task<TicketDetailDto> FlagCandidate(int id, [FromQuery] bool flag = true) => tickets.FlagKnowledgeCandidateAsync(Me, id, flag);

    [HttpPost("{id:int}/confirm")]
    [Authorize(Roles = Roles.Requesters)]
    public Task<TicketDetailDto> Confirm(int id) => tickets.ConfirmClosureAsync(Me, id);

    [HttpPost("{id:int}/reopen")]
    [Authorize(Roles = Roles.Requesters)]
    public Task<TicketDetailDto> Reopen(int id, ReopenRequest req) => tickets.ReopenAsync(Me, id, req);

    [HttpPost("{id:int}/feedback")]
    [Authorize(Roles = Roles.Requesters)]
    public Task<TicketDetailDto> Feedback(int id, FeedbackRequest req) => tickets.SubmitFeedbackAsync(Me, id, req);

    /// <summary>Upload evidence (FR6): up to 5 files, 10 MB each.</summary>
    [HttpPost("{id:int}/attachments")]
    [RequestSizeLimit(55 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 55 * 1024 * 1024)]
    public Task<TicketDetailDto> Upload(int id, [FromForm] List<IFormFile> files) => tickets.AddAttachmentsAsync(Me, id, files);

    [HttpGet("{id:int}/attachments/{attachmentId:int}")]
    public async Task<IActionResult> Download(int id, int attachmentId, [FromQuery] bool inline = false)
    {
        var (meta, content) = await tickets.OpenAttachmentAsync(Me, id, attachmentId);
        // Only images are ever rendered inline; everything else downloads, so uploaded HTML/PDF cannot run in our origin.
        Response.Headers.XContentTypeOptions = "nosniff";
        if (inline && AttachmentStorage.IsImage(meta.ContentType))
            return File(content, meta.ContentType);
        return File(content, meta.ContentType, meta.OriginalFileName);
    }

    [HttpGet("attachment-rules")]
    public object AttachmentRules() => new
    {
        storage.Options.MaxFilesPerTicket,
        MaxFileMegabytes = storage.Options.MaxFileBytes / 1024 / 1024,
        Allowed = new[] { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".pdf", ".docx", ".xlsx", ".txt", ".log" },
    };
}
