using System.ComponentModel.DataAnnotations;
using Dgp.Api.Data;
using Dgp.Api.Domain;
using Dgp.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dgp.Api.Services;

public class BookingRequest
{
    [Required] public int? FacilityId { get; set; }
    [Required] public DateTime? StartAt { get; set; }
    [Required] public DateTime? EndAt { get; set; }
    [Required, StringLength(300, MinimumLength = 3)] public string Purpose { get; set; } = "";
    [StringLength(1000)] public string? SpecialRequirements { get; set; }
    [Range(1, 1000)] public int? Attendees { get; set; }
}

public class BookingDecisionRequest
{
    [Required] public bool? Approve { get; set; }
    [Required, StringLength(1000, MinimumLength = 3)] public string Reason { get; set; } = "";
    /// <summary>Allow approval even though the facility is not Ready (recorded in the audit log).</summary>
    public bool OverrideReadiness { get; set; }
}

public class CancelBookingRequest
{
    [StringLength(1000)] public string? Reason { get; set; }
}

public class BookingQuery
{
    public BookingStatus? Status { get; set; }
    public int? FacilityId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public bool Mine { get; set; }
}

public record BookingHistoryDto(string Action, string? Details, PersonRef Actor, DateTime CreatedAt);

public record BookingDto(
    int Id, string Number, PlaceRef Facility, string FacilityReadiness, PersonRef Requester,
    DateTime StartAt, DateTime EndAt, string Purpose, string? SpecialRequirements, int? Attendees,
    string Status, PersonRef? DecidedBy, string? DecisionReason, DateTime? DecidedAt,
    int? PreparationTicketId, DateTime CreatedAt, IReadOnlyList<BookingHistoryDto>? History);

/// <summary>Calendar entry; requester details are only shown for one's own bookings or to technical staff.</summary>
public record CalendarEntryDto(int Id, int FacilityId, string FacilityCode, DateTime StartAt, DateTime EndAt, string Status, string? Purpose, bool IsMine);

/// <summary>
/// Governed booking workflow (FR15–FR21): availability visibility, conflict prevention, and
/// accountable decisions. Bookings are linked to facility readiness and can trigger a preparation ticket.
/// </summary>
public class BookingService(
    AppDbContext db, AuditService audit, NotificationService notify, TicketService tickets, TimeProvider clock)
{
    private static readonly TimeSpan MaxDuration = TimeSpan.FromHours(12);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // هنا منطق الحجز كامل: نتحقق، بعدين نحفظ، بعدين نسجل في الـ Audit ونرسل تنبيه للفنيين
    public async Task<BookingDto> CreateAsync(Actor actor, BookingRequest req)
    {
        if (actor.Role != UserRole.AcademicStaff)
            throw AppException.Forbidden("Only Academic Staff can request bookings.");

        // تحقق 1: الوقت منطقي (مو بالماضي، النهاية بعد البداية، وما يزيد عن 12 ساعة)
        // تحقق 2: المعمل موجود ومتاح للحجز، وعدد الحضور ما يزيد عن سعته
        var (start, end) = ValidateWindow(req);
        var facility = await db.Facilities.FindAsync(req.FacilityId) ?? throw AppException.BadRequest("Facility does not exist.");
        if (!facility.IsBookable) throw AppException.BadRequest($"{facility.Name} is not available for booking.");
        if (req.Attendees > facility.Capacity)
            throw AppException.BadRequest($"{facility.Name} holds {facility.Capacity} people; {req.Attendees} requested.");
        // تحقق 3 وأهم واحد: ما فيه حجز ثاني معتمد في نفس المعمل ونفس الوقت (منع التعارض)
        await EnsureNoConflictAsync(actor.Id, facility.Id, start, end, excludeId: null);

        var booking = new Booking
        {
            FacilityId = facility.Id, Facility = facility, RequesterId = actor.Id, StartAt = start, EndAt = end,
            Purpose = req.Purpose.Trim(), SpecialRequirements = Clean(req.SpecialRequirements), Attendees = req.Attendees,
            Number = $"TMP-{Guid.NewGuid():N}"[..32], CreatedAt = Now, UpdatedAt = Now,
        };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        // بعد الحفظ نعطي الحجز رقم مرتب زي BKG-2026-00012، ونضيفه لسجل تاريخ الحجز
        booking.Number = $"BKG-{booking.CreatedAt:yyyy}-{booking.Id:D5}";
        AddHistory(booking, actor.Id, "Requested", $"{facility.Code} {start:yyyy-MM-dd HH:mm}–{end:HH:mm} UTC");
        audit.Record(actor.Id, "booking.request", "Booking", booking.Id, new { facility = facility.Code, start, end });

        // نرسل تنبيه لكل الفنيين إن فيه طلب حجز جديد ينتظر قرارهم
        var staff = await db.Users.Where(u => u.Role == UserRole.TechnicalStaff && u.IsActive).Select(u => u.Id).ToListAsync();
        notify.NotifyMany(staff, $"Booking request {booking.Number}", $"{facility.Name}, {start:ddd dd MMM HH:mm} UTC", Link(booking.Id));
        await db.SaveChangesAsync();
        return await GetAsync(actor, booking.Id);
    }

    /// <summary>Modify a booking (FR21). An approved booking that is changed goes back for a new decision.</summary>
    public async Task<BookingDto> UpdateAsync(Actor actor, int id, BookingRequest req)
    {
        var b = await LoadAsync(id);
        if (b.RequesterId != actor.Id) throw AppException.NotFound("Booking");
        if (b.Status is not (BookingStatus.Requested or BookingStatus.Approved))
            throw AppException.Conflict($"A {b.Status} booking cannot be modified.");
        if (b.StartAt <= Now) throw AppException.Conflict("A booking that has started cannot be modified.");

        var (start, end) = ValidateWindow(req);
        var facility = await db.Facilities.FindAsync(req.FacilityId) ?? throw AppException.BadRequest("Facility does not exist.");
        if (!facility.IsBookable) throw AppException.BadRequest($"{facility.Name} is not available for booking.");
        await EnsureNoConflictAsync(actor.Id, facility.Id, start, end, excludeId: b.Id);

        var before = $"{b.Facility.Code} {b.StartAt:yyyy-MM-dd HH:mm}–{b.EndAt:HH:mm}";
        var wasApproved = b.Status == BookingStatus.Approved;
        b.FacilityId = facility.Id;
        b.Facility = facility;
        b.StartAt = start;
        b.EndAt = end;
        b.Purpose = req.Purpose.Trim();
        b.SpecialRequirements = Clean(req.SpecialRequirements);
        b.Attendees = req.Attendees;
        b.UpdatedAt = Now;
        if (wasApproved)
        {
            b.Status = BookingStatus.Requested;
            b.DecidedAt = null;
            b.DecidedById = null;
            b.DecisionReason = null;
        }

        AddHistory(b, actor.Id, "Modified", $"{before} → {facility.Code} {start:yyyy-MM-dd HH:mm}–{end:HH:mm}" +
                                            (wasApproved ? " (returned for re-approval)" : ""));
        audit.Record(actor.Id, "booking.modify", "Booking", b.Id, new { start, end, facility = facility.Code });
        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    public async Task<BookingDto> CancelAsync(Actor actor, int id, CancelBookingRequest req)
    {
        var b = await LoadAsync(id);
        if (!actor.IsTechnical && b.RequesterId != actor.Id) throw AppException.NotFound("Booking");
        if (b.Status is not (BookingStatus.Requested or BookingStatus.Approved))
            throw AppException.Conflict($"A {b.Status} booking cannot be cancelled.");

        b.Status = BookingStatus.Cancelled;
        b.UpdatedAt = Now;
        AddHistory(b, actor.Id, "Cancelled", Clean(req.Reason));
        audit.Record(actor.Id, "booking.cancel", "Booking", b.Id, new { reason = req.Reason });
        if (actor.Id != b.RequesterId)
            notify.Notify(b.RequesterId, $"Booking {b.Number} cancelled", req.Reason ?? "Cancelled by technical staff.", Link(b.Id));
        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    /// <summary>Approve or reject with a recorded reason (FR20).</summary>
    // هنا يشتغل لما الفني يضغط Approve أو Reject. والسبب إجباري ويتسجل
    public async Task<BookingDto> DecideAsync(Actor actor, int id, BookingDecisionRequest req)
    {
        if (!actor.IsTechnical) throw AppException.Forbidden();
        var b = await LoadAsync(id);
        if (b.Status != BookingStatus.Requested) throw AppException.Conflict($"Booking is already {b.Status}.");

        var approve = req.Approve!.Value;
        if (approve)
        {
            if (b.EndAt <= Now) throw AppException.Conflict("This booking window has already passed.");
            await EnsureNoConflictAsync(actor.Id, b.FacilityId, b.StartAt, b.EndAt, excludeId: b.Id);
            // ربط الحجز بجاهزية المعمل: إذا المعمل Not Ready ما تنقبل الموافقة إلا بتجاوز صريح يتسجل في الـ Audit
            if (b.Facility.Readiness == ReadinessStatus.NotReady && !req.OverrideReadiness)
                throw AppException.Conflict($"{b.Facility.Name} is currently Not Ready. Resolve the readiness issue or approve with an explicit override.");
        }

        b.Status = approve ? BookingStatus.Approved : BookingStatus.Rejected;
        b.DecidedById = actor.Id;
        b.DecidedAt = Now;
        b.DecisionReason = req.Reason.Trim();
        b.UpdatedAt = Now;
        AddHistory(b, actor.Id, approve ? "Approved" : "Rejected",
            b.DecisionReason + (approve && req.OverrideReadiness && b.Facility.Readiness == ReadinessStatus.NotReady ? " [readiness override]" : ""));
        audit.Record(actor.Id, approve ? "booking.approve" : "booking.reject", "Booking", b.Id,
            new { reason = b.DecisionReason, readinessOverride = approve && req.OverrideReadiness });

        // إذا الدكتور طلب متطلبات خاصة (برنامج، جهاز إضافي)، النظام يفتح تذكرة تجهيز للفنيين تلقائياً
        if (approve && b.SpecialRequirements is not null && b.PreparationTicketId is null)
        {
            var prep = await tickets.CreatePreparationTicketAsync(b, actor.Id);
            b.PreparationTicketId = prep.Id;
            AddHistory(b, actor.Id, "PreparationTicket", $"Opened {prep.Number} for special requirements.");
        }

        notify.Notify(b.RequesterId, $"Booking {b.Number} {b.Status}", b.DecisionReason, Link(b.Id));
        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    public async Task<IReadOnlyList<BookingDto>> ListAsync(Actor actor, BookingQuery q)
    {
        var query = db.Bookings.AsNoTracking().Include(b => b.Facility).Include(b => b.Requester).Include(b => b.DecidedBy).AsQueryable();
        if (!actor.IsTechnical || q.Mine) query = query.Where(b => b.RequesterId == actor.Id);
        if (q.Status is { } s) query = query.Where(b => b.Status == s);
        if (q.FacilityId is { } f) query = query.Where(b => b.FacilityId == f);
        if (q.From is { } from) query = query.Where(b => b.EndAt > from.ToUniversalTime());
        if (q.To is { } to) query = query.Where(b => b.StartAt < to.ToUniversalTime());

        var list = await query.OrderBy(b => b.Status == BookingStatus.Requested ? 0 : 1).ThenBy(b => b.StartAt).Take(500).ToListAsync();
        return list.Select(b => ToDto(b, null)).ToList();
    }

    public async Task<BookingDto> GetAsync(Actor actor, int id)
    {
        var b = await db.Bookings.AsNoTracking()
            .Include(x => x.Facility).Include(x => x.Requester).Include(x => x.DecidedBy)
            .Include(x => x.History).ThenInclude(h => h.Actor)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id) ?? throw AppException.NotFound("Booking");
        if (!actor.IsTechnical && b.RequesterId != actor.Id) throw AppException.NotFound("Booking");
        return ToDto(b, b.History.OrderBy(h => h.CreatedAt).ThenBy(h => h.Id)
            .Select(h => new BookingHistoryDto(h.Action, h.Details, new PersonRef(h.Actor.Id, h.Actor.FullName), h.CreatedAt)).ToList());
    }

    /// <summary>Calendar view (FR17): approved and pending bookings in a window, without exposing other people's details.</summary>
    public async Task<IReadOnlyList<CalendarEntryDto>> CalendarAsync(Actor actor, DateTime from, DateTime to, int? facilityId)
    {
        from = from.ToUniversalTime();
        to = to.ToUniversalTime();
        if (to <= from || to - from > TimeSpan.FromDays(62)) throw AppException.BadRequest("Calendar range must be between 1 and 62 days.");

        var query = db.Bookings.AsNoTracking().Include(b => b.Facility)
            .Where(b => b.StartAt < to && b.EndAt > from && (b.Status == BookingStatus.Approved || b.Status == BookingStatus.Requested));
        if (facilityId is { } f) query = query.Where(b => b.FacilityId == f);

        var list = await query.OrderBy(b => b.StartAt).ToListAsync();
        return list.Select(b =>
        {
            var visible = actor.IsTechnical || b.RequesterId == actor.Id;
            return new CalendarEntryDto(b.Id, b.FacilityId, b.Facility.Code, b.StartAt, b.EndAt, b.Status.ToString(),
                visible ? b.Purpose : null, b.RequesterId == actor.Id);
        }).ToList();
    }

    /// <summary>Overlap check (FR18): [start, end) intervals for the same facility may not intersect an approved booking.</summary>
    // دالة كشف التعارض: تدور على أي حجز "معتمد" في نفس المعمل يتداخل وقته مع الوقت المطلوب
    public async Task EnsureNoConflictAsync(int actorId, int facilityId, DateTime start, DateTime end, int? excludeId)
    {
        var clash = await db.Bookings.AsNoTracking()
            .Where(b => b.FacilityId == facilityId && b.Status == BookingStatus.Approved && b.Id != (excludeId ?? 0))
            // معادلة التداخل: الحجزين يتعارضون إذا كل واحد يبدأ قبل ما ينتهي الثاني
            // يعني 8-10 و 10-12 ما يتعارضون، لكن 8-10 و 9-11 يتعارضون
            .Where(b => b.StartAt < end && start < b.EndAt)
            .OrderBy(b => b.StartAt)
            .FirstOrDefaultAsync();
        if (clash is null) return;

        // Rejected attempts are recorded so conflict pressure shows up in the booking dashboard.
        // حتى المحاولة المرفوضة نسجلها، عشان الإدارة تشوف في التقارير وش المعامل اللي عليها ضغط
        audit.Record(actorId, "booking.conflict", "LabFacility", facilityId, new { start, end, clash = clash.Number });
        await db.SaveChangesAsync();
        throw AppException.Conflict($"The facility is already booked {clash.StartAt:yyyy-MM-dd HH:mm}–{clash.EndAt:HH:mm} UTC ({clash.Number}).");
    }

    private (DateTime Start, DateTime End) ValidateWindow(BookingRequest req)
    {
        var start = req.StartAt!.Value.ToUniversalTime();
        var end = req.EndAt!.Value.ToUniversalTime();
        if (end <= start) throw AppException.BadRequest("End time must be after start time.");
        if (end - start > MaxDuration) throw AppException.BadRequest($"A booking may last at most {MaxDuration.TotalHours:0} hours.");
        if (start < Now.AddMinutes(-5)) throw AppException.BadRequest("Bookings cannot start in the past.");
        return (start, end);
    }

    private async Task<Booking> LoadAsync(int id) =>
        await db.Bookings.Include(b => b.Facility).FirstOrDefaultAsync(b => b.Id == id) ?? throw AppException.NotFound("Booking");

    private void AddHistory(Booking b, int actorId, string action, string? details) =>
        db.BookingHistory.Add(new BookingHistory { BookingId = b.Id, ActorId = actorId, Action = action, Details = details, CreatedAt = Now });

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    public static string Link(int id) => $"#/bookings/{id}";

    private static BookingDto ToDto(Booking b, IReadOnlyList<BookingHistoryDto>? history) => new(
        b.Id, b.Number, new PlaceRef(b.Facility.Id, b.Facility.Code, b.Facility.Name), b.Facility.Readiness.ToString(),
        new PersonRef(b.Requester.Id, b.Requester.FullName), b.StartAt, b.EndAt, b.Purpose, b.SpecialRequirements, b.Attendees,
        b.Status.ToString(), b.DecidedBy is null ? null : new PersonRef(b.DecidedBy.Id, b.DecidedBy.FullName),
        b.DecisionReason, b.DecidedAt, b.PreparationTicketId, b.CreatedAt, history);
}
