using Dgp.Api.Domain;
using Dgp.Api.Infrastructure;
using Dgp.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Dgp.Api.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
public class BookingsController(BookingService bookings) : ControllerBase
{
    private Actor Me => Actor.From(User);

    [HttpGet]
    public Task<IReadOnlyList<BookingDto>> List([FromQuery] BookingQuery query) => bookings.ListAsync(Me, query);

    [HttpGet("calendar")]
    public Task<IReadOnlyList<CalendarEntryDto>> Calendar([FromQuery] DateTime from, [FromQuery] DateTime to, [FromQuery] int? facilityId) =>
        bookings.CalendarAsync(Me, from, to, facilityId);

    [HttpGet("{id:int}")]
    public Task<BookingDto> Get(int id) => bookings.GetAsync(Me, id);

    // هنا يوصل طلب الحجز في السيرفر. [Authorize] يعني بس الدكاترة (Academic Staff) يقدرون يحجزون
    [HttpPost]
    [Authorize(Roles = Roles.Academic)]
    public async Task<ActionResult<BookingDto>> Create(BookingRequest req)
    {
        var created = await bookings.CreateAsync(Me, req);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Academic)]
    public Task<BookingDto> Update(int id, BookingRequest req) => bookings.UpdateAsync(Me, id, req);

    [HttpPost("{id:int}/cancel")]
    public Task<BookingDto> Cancel(int id, CancelBookingRequest req) => bookings.CancelAsync(Me, id, req);

    [HttpPost("{id:int}/decision")]
    [Authorize(Roles = Roles.Technical)]
    public Task<BookingDto> Decide(int id, BookingDecisionRequest req) => bookings.DecideAsync(Me, id, req);
}

[ApiController]
[Route("api/facilities")]
[Authorize]
public class FacilitiesController(FacilityService facilities, QrService qr) : ControllerBase
{
    private Actor Me => Actor.From(User);

    [HttpGet]
    public Task<IReadOnlyList<FacilityDto>> List([FromQuery] bool bookableOnly = false) => facilities.ListAsync(bookableOnly);

    [HttpGet("{id:int}")]
    public Task<FacilityDetailDto> Get(int id) => facilities.GetAsync(id);

    [HttpPost]
    [Authorize(Roles = Roles.Technical)]
    public Task<FacilityDto> Create(FacilityRequest req) => facilities.CreateAsync(Me, req);

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Technical)]
    public Task<FacilityDto> Update(int id, FacilityRequest req) => facilities.UpdateAsync(Me, id, req);

    [HttpPost("{id:int}/readiness")]
    [Authorize(Roles = Roles.Technical)]
    public Task<FacilityDto> Readiness(int id, ReadinessRequest req) => facilities.UpdateReadinessAsync(Me, id, req);

    [HttpGet("{id:int}/qr.png")]
    [Authorize(Roles = Roles.Technical)]
    public async Task<IActionResult> QrImage(int id)
    {
        var detail = await facilities.GetAsync(id);
        var code = detail.QrCode ?? throw AppException.NotFound("QR code");
        return File(QrService.RenderPng(qr.LabelUrl(code)), "image/png");
    }
}

[ApiController]
[Route("api/assets")]
[Authorize]
public class AssetsController(FacilityService facilities, QrService qr) : ControllerBase
{
    private Actor Me => Actor.From(User);

    [HttpGet]
    public Task<List<AssetDto>> List([FromQuery] int? facilityId, [FromQuery] string? search) => facilities.ListAssetsAsync(facilityId, search);

    [HttpGet("{id:int}")]
    public Task<AssetDetailDto> Get(int id) => facilities.GetAssetAsync(id);

    [HttpPost]
    [Authorize(Roles = Roles.Technical)]
    public Task<AssetDto> Create(AssetRequest req) => facilities.CreateAssetAsync(Me, req);

    [HttpPost("{id:int}/readiness")]
    [Authorize(Roles = Roles.Technical)]
    public Task<AssetDto> Readiness(int id, ReadinessRequest req) => facilities.UpdateAssetReadinessAsync(Me, id, req);

    [HttpPost("{id:int}/maintenance")]
    [Authorize(Roles = Roles.Technical)]
    public Task<MaintenanceDto> Maintenance(int id, MaintenanceRequest req) => facilities.AddMaintenanceAsync(Me, id, req);

    [HttpGet("{id:int}/qr.png")]
    [Authorize(Roles = Roles.Technical)]
    public async Task<IActionResult> QrImage(int id)
    {
        var detail = await facilities.GetAssetAsync(id);
        var code = detail.QrCode ?? throw AppException.NotFound("QR code");
        return File(QrService.RenderPng(qr.LabelUrl(code)), "image/png");
    }
}

[ApiController]
[Route("api/qr")]
[Authorize]
public class QrController(FacilityService facilities) : ControllerBase
{
    /// <summary>Resolve a scanned label (FR29) and open the full record. Every scan is logged.</summary>
    [HttpGet("{code}")]
    public Task<QrLookupDto> Lookup(string code) => facilities.LookupQrAsync(Actor.From(User), code);
}

[ApiController]
[Route("api/kb")]
[Authorize]
public class KnowledgeBaseController(KnowledgeBaseService kb) : ControllerBase
{
    private Actor Me => Actor.From(User);

    [HttpGet]
    public Task<IReadOnlyList<ArticleDto>> List([FromQuery] string? search, [FromQuery] TicketCategory? category, [FromQuery] bool includeRetired = false) =>
        kb.ListAsync(search, category, includeRetired && User.IsTechnical());

    [HttpGet("{id:int}")]
    public Task<ArticleDto> Get(int id) => kb.GetAsync(id);

    [HttpPost]
    [Authorize(Roles = Roles.Technical)]
    public Task<ArticleDto> Create(ArticleRequest req) => kb.CreateAsync(Me, req);

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Technical)]
    public Task<ArticleDto> Update(int id, ArticleRequest req) => kb.UpdateAsync(Me, id, req);

    [HttpPost("{id:int}/retire")]
    [Authorize(Roles = Roles.Technical)]
    public Task<ArticleDto> Retire(int id, [FromQuery] bool retired = true) => kb.SetRetiredAsync(Me, id, retired);
}

[ApiController]
[Route("api/chatbot")]
[Authorize(Roles = Roles.Requesters)]
public class ChatbotController(ChatbotService chatbot) : ControllerBase
{
    private Actor Me => Actor.From(User);

    [HttpPost("sessions")]
    public Task<ChatSessionDto> Start(StartChatRequest req) => chatbot.StartAsync(Me, req);

    [HttpGet("sessions/{id:guid}")]
    public Task<ChatSessionDto> Get(Guid id) => chatbot.GetAsync(Me, id);

    [HttpPost("sessions/{id:guid}/messages")]
    [EnableRateLimiting("chat")]
    public Task<ChatSessionDto> Send(Guid id, ChatMessageRequest req) => chatbot.SendAsync(Me, id, req);

    [HttpPost("sessions/{id:guid}/feedback")]
    public Task<ChatSessionDto> Feedback(Guid id, ChatFeedbackRequest req) => chatbot.FeedbackAsync(Me, id, req);

    /// <summary>Turn the chat into a pre-filled ticket draft (FR28).</summary>
    [HttpPost("sessions/{id:guid}/escalate")]
    public Task<TicketDraftDto> Escalate(Guid id) => chatbot.EscalateAsync(Me, id);
}

[ApiController]
[Route("api/reports")]
[Authorize(Roles = Roles.Technical)]
public class ReportsController(ReportService reports) : ControllerBase
{
    [HttpGet("dashboard")]
    public Task<DashboardDto> Dashboard([FromQuery] DateTime? from, [FromQuery] DateTime? to) => reports.DashboardAsync(from, to);
}
