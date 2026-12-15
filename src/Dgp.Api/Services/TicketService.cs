using System.Text.Json;
using Dgp.Api.Data;
using Dgp.Api.Domain;
using Dgp.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dgp.Api.Services;

/// <summary>
/// Ticket lifecycle (FR4–FR14, FR25). Every state change is timestamped, written to the ticket's
/// update history and to the audit log, and the people involved are notified (FR23).
/// </summary>
public class TicketService(
    AppDbContext db, SlaPolicy sla, AuditService audit, NotificationService notify,
    AttachmentStorage storage, QrService qr, TimeProvider clock)
{
    /// <summary>Transitions technical staff may perform. Requesters only confirm closure or reopen.</summary>
    // هذي "خريطة الحالات" (State machine): من كل حالة، وش الحالات المسموح ننتقل لها
    // مثلاً ما تقدر تقفل تذكرة New على طول، لازم تمر بالحل أول
    public static readonly IReadOnlyDictionary<TicketStatus, TicketStatus[]> StaffTransitions =
        new Dictionary<TicketStatus, TicketStatus[]>
        {
            [TicketStatus.New] = [TicketStatus.Assigned, TicketStatus.InProgress],
            [TicketStatus.Assigned] = [TicketStatus.InProgress, TicketStatus.Resolved],
            [TicketStatus.InProgress] = [TicketStatus.Resolved],
            [TicketStatus.Resolved] = [TicketStatus.Closed, TicketStatus.InProgress],
            [TicketStatus.Closed] = [],
        };

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ---------- Create ----------

    // هنا تنشأ التذكرة في السيرفر. الفني ما يقدر يفتح تذكرة، بس الطالب والدكتور
    public async Task<TicketDetailDto> CreateAsync(Actor actor, CreateTicketRequest req)
    {
        if (actor.IsTechnical)
            throw AppException.Forbidden("Tickets are submitted by Students and Academic Staff.");

        var ticket = new Ticket
        {
            Title = req.Title.Trim(),
            Description = req.Description.Trim(),
            Category = req.Category!.Value,
            Priority = req.Priority!.Value,
            RequesterId = actor.Id,
            CreatedAt = Now,
            UpdatedAt = Now,
        };

        await ApplyLocationAsync(ticket, req, actor.Id);
        await LinkChatbotSessionAsync(ticket, req.ChatbotSessionId, actor.Id);
        // نربط التذكرة بالجهاز/المعمل وبمحادثة الشات، وبعدها نحسب مواعيد الـ SLA (متى لازم الرد ومتى لازم الحل) حسب الأولوية
        sla.ApplyDueDates(ticket);

        await SaveWithNumberAsync(ticket, actor.Id, "Ticket submitted.");
        audit.Record(actor.Id, "ticket.create", "Ticket", ticket.Id,
            new { ticket.Number, ticket.Category, ticket.Priority, ticket.AssetId, viaQr = ticket.AssetIdentifiedByQr, ticket.ChatbotSessionId });
        notify.NotifyMany(await TechnicalStaffIdsAsync(), $"New ticket {ticket.Number}",
            $"{ticket.Priority} · {ticket.Category}: {ticket.Title}", TicketLink(ticket.Id));
        await db.SaveChangesAsync();

        return await GetAsync(actor, ticket.Id);
    }

    /// <summary>Opens a preparation ticket on behalf of the platform when a booking with special requirements is approved.</summary>
    public async Task<Ticket> CreatePreparationTicketAsync(Booking booking, int approverId)
    {
        var ticket = new Ticket
        {
            Title = $"Prepare {booking.Facility.Code} for booking {booking.Number}",
            Description = $"Special requirements: {booking.SpecialRequirements}\n" +
                          $"Booking window: {booking.StartAt:yyyy-MM-dd HH:mm} – {booking.EndAt:HH:mm} (UTC)\nPurpose: {booking.Purpose}",
            Category = TicketCategory.Facility,
            Priority = TicketPriority.Medium,
            RequesterId = booking.RequesterId,
            FacilityId = booking.FacilityId,
            BookingId = booking.Id,
            AssigneeId = approverId,
            Status = TicketStatus.Assigned,
            CreatedAt = Now,
            AssignedAt = Now,
            UpdatedAt = Now,
        };
        sla.ApplyDueDates(ticket);
        // Must be ready before the session starts.
        if (booking.StartAt < ticket.ResolutionDueAt) ticket.ResolutionDueAt = booking.StartAt;

        await SaveWithNumberAsync(ticket, approverId, $"Created automatically from approved booking {booking.Number}.");
        audit.Record(approverId, "ticket.create_preparation", "Ticket", ticket.Id, new { booking = booking.Number });
        return ticket;
    }

    private async Task SaveWithNumberAsync(Ticket ticket, int authorId, string note)
    {
        ticket.Number = $"TMP-{Guid.NewGuid():N}"[..32];
        ticket.Updates.Add(new TicketUpdate
        {
            AuthorId = authorId, Type = TicketUpdateType.Created, ToStatus = ticket.Status, Note = note, CreatedAt = Now,
        });
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync();
        // Human-friendly identifier derived from the database key, so it is unique and gap-free per year (FR7).
        ticket.Number = $"TCK-{ticket.CreatedAt:yyyy}-{ticket.Id:D5}";
        await db.SaveChangesAsync();
    }

    private async Task ApplyLocationAsync(Ticket ticket, CreateTicketRequest req, int userId)
    {
        if (!string.IsNullOrWhiteSpace(req.QrCode))
        {
            // The scan itself was logged when the label was looked up; here we only resolve it.
            var resolved = await qr.ResolveAsync(req.QrCode, userId, logScan: false);
            ticket.AssetId = resolved.AssetId;
            ticket.FacilityId = resolved.FacilityId;
            ticket.AssetIdentifiedByQr = true;
            return;
        }

        if (req.AssetId is { } assetId)
        {
            var asset = await db.Assets.FindAsync(assetId) ?? throw AppException.BadRequest("Selected asset does not exist.");
            ticket.AssetId = asset.Id;
            ticket.FacilityId = asset.FacilityId;
        }
        else if (req.FacilityId is { } facilityId)
        {
            if (!await db.Facilities.AnyAsync(f => f.Id == facilityId))
                throw AppException.BadRequest("Selected facility does not exist.");
            ticket.FacilityId = facilityId;
        }
    }

    private async Task LinkChatbotSessionAsync(Ticket ticket, Guid? sessionId, int userId)
    {
        if (sessionId is null) return;
        var session = await db.ChatbotSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId)
                      ?? throw AppException.BadRequest("Chatbot session not found.");
        if (await db.Tickets.AnyAsync(t => t.ChatbotSessionId == session.Id))
            throw AppException.Conflict("A ticket was already created from this chatbot session.");

        session.Outcome = ChatbotOutcome.Escalated;
        session.EndedAt ??= Now;
        ticket.ChatbotSessionId = session.Id;
        ticket.FacilityId ??= session.FacilityId;
        ticket.AssetId ??= session.AssetId;
    }

    // ---------- Query ----------

    public async Task<PagedResult<TicketSummaryDto>> ListAsync(Actor actor, TicketQuery q)
    {
        var query = db.Tickets.AsNoTracking().AsQueryable();

        if (!actor.IsTechnical) query = query.Where(t => t.RequesterId == actor.Id);
        else if (q.Mine) query = query.Where(t => t.AssigneeId == actor.Id);

        if (q.Status is { } s) query = query.Where(t => t.Status == s);
        if (q.OpenOnly) query = query.Where(t => t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed);
        if (q.Category is { } c) query = query.Where(t => t.Category == c);
        if (q.Priority is { } p) query = query.Where(t => t.Priority == p);
        if (q.FacilityId is { } f) query = query.Where(t => t.FacilityId == f);
        if (q.AssigneeId is { } a && actor.IsTechnical) query = query.Where(t => t.AssigneeId == a);
        if (q.From is { } from) query = query.Where(t => t.CreatedAt >= from.ToUniversalTime());
        if (q.To is { } to) query = query.Where(t => t.CreatedAt < to.ToUniversalTime());
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim().ToLower();
            query = query.Where(t => t.Number.ToLower().Contains(term) || t.Title.ToLower().Contains(term) || t.Description.ToLower().Contains(term));
        }

        var pageSize = Math.Clamp(q.PageSize, 1, 100);
        var page = Math.Max(1, q.Page);
        var total = await query.CountAsync();
        var items = await query
            .Include(t => t.Requester).Include(t => t.Assignee).Include(t => t.Facility).Include(t => t.Asset).Include(t => t.Attachments)
            .OrderByDescending(t => t.Priority == TicketPriority.Critical && t.Status != TicketStatus.Closed && t.Status != TicketStatus.Resolved)
            .ThenByDescending(t => t.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();

        return new PagedResult<TicketSummaryDto>(items.Select(ToSummary).ToList(), total, page, pageSize);
    }

    public async Task<TicketDetailDto> GetAsync(Actor actor, int id)
    {
        var t = await db.Tickets.AsNoTracking()
            .Include(x => x.Requester).Include(x => x.Assignee).Include(x => x.Facility).Include(x => x.Asset)
            .Include(x => x.Attachments).Include(x => x.Feedback)
            .Include(x => x.Updates).ThenInclude(u => u.Author)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id) ?? throw AppException.NotFound("Ticket");
        EnsureCanView(actor, t);

        List<ChatLineDto>? transcript = null;
        if (t.ChatbotSessionId is { } sid)
        {
            transcript = await db.ChatbotMessages.AsNoTracking().Where(m => m.SessionId == sid)
                .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                .Select(m => new ChatLineDto(m.Sender.ToString(), m.Content, m.CreatedAt)).ToListAsync();
        }

        var allowed = actor.IsTechnical
            ? StaffTransitions[t.Status].Select(x => x.ToString()).ToList()
            : t.Status == TicketStatus.Resolved && t.RequesterId == actor.Id ? ["Closed", "Reopen"] : [];

        return new TicketDetailDto(
            ToSummary(t), t.Description, t.ResolutionSummary, t.ReopenCount, t.AssetIdentifiedByQr, t.KnowledgeCandidate, t.BookingId,
            t.AssignedAt, t.FirstResponseAt, t.ResolvedAt, t.ClosedAt, t.ResponseDueAt,
            t.Updates.OrderBy(u => u.CreatedAt).ThenBy(u => u.Id).Select(u => new TicketUpdateDto(
                u.Id, u.Type.ToString(), u.FromStatus?.ToString(), u.ToStatus?.ToString(), u.Note,
                new PersonRef(u.Author.Id, u.Author.FullName), u.CreatedAt)).ToList(),
            t.Attachments.OrderBy(a => a.Id).Select(ToDto).ToList(),
            t.Feedback is null ? null : new FeedbackDto(t.Feedback.Rating, t.Feedback.Comment, t.Feedback.CreatedAt),
            transcript, allowed);
    }

    // ---------- Technical staff actions ----------

    // هنا يشتغل لما الفني يضغط Assign: نحدد مين المسؤول عن التذكرة، ونبلّغه ونبلّغ صاحب التذكرة
    public async Task<TicketDetailDto> AssignAsync(Actor actor, int id, AssignTicketRequest req)
    {
        RequireTechnical(actor);
        var t = await LoadForUpdateAsync(id);
        if (t.Status is TicketStatus.Resolved or TicketStatus.Closed)
            throw AppException.Conflict($"A {t.Status} ticket cannot be reassigned.");

        var assignee = await db.Users.FirstOrDefaultAsync(u => u.Id == req.AssigneeId && u.Role == UserRole.TechnicalStaff && u.IsActive)
                       ?? throw AppException.BadRequest("Assignee must be an active technical staff member.");
        if (t.AssigneeId == assignee.Id) throw AppException.Conflict($"Ticket is already assigned to {assignee.FullName}.");

        var previous = t.AssigneeId;
        var from = t.Status;
        t.AssigneeId = assignee.Id;
        if (t.Status == TicketStatus.New) t.Status = TicketStatus.Assigned;
        t.AssignedAt ??= Now;
        Touch(t);

        AddUpdate(t, actor.Id, TicketUpdateType.Assignment, from, t.Status,
            previous is null ? $"Assigned to {assignee.FullName}." : $"Reassigned to {assignee.FullName}." + Suffix(req.Note));
        audit.Record(actor.Id, previous is null ? "ticket.assign" : "ticket.reassign", "Ticket", t.Id,
            new { from = previous, to = assignee.Id });

        if (assignee.Id != actor.Id)
            notify.Notify(assignee.Id, $"Ticket {t.Number} assigned to you", t.Title, TicketLink(t.Id));
        notify.Notify(t.RequesterId, $"Ticket {t.Number} assigned", $"{assignee.FullName} is handling your request.", TicketLink(t.Id));

        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    public async Task<TicketDetailDto> ChangeStatusAsync(Actor actor, int id, ChangeStatusRequest req)
    {
        RequireTechnical(actor);
        var t = await LoadForUpdateAsync(id);
        var to = req.Status!.Value;
        var from = t.Status;

        // هنا يشتغل لما الفني يضغط Start work أو Resolve: أول شي نتأكد إن الانتقال مسموح في خريطة الحالات
        if (!StaffTransitions[from].Contains(to))
            throw AppException.Conflict($"Cannot move a ticket from {from} to {to}.");

        if (to == TicketStatus.Resolved)
        {
            // قاعدة حوكمة من نتائج GP1: ما تنحل تذكرة بدون ملخص للحل (10 أحرف على الأقل)، عشان يتوثق وش انسوى
            // Governance rule from the GP1 findings: no resolution without a documented summary.
            if (string.IsNullOrWhiteSpace(req.ResolutionSummary) || req.ResolutionSummary.Trim().Length < 10)
                throw AppException.BadRequest("A resolution summary (at least 10 characters) is required to resolve a ticket.");
            t.ResolutionSummary = req.ResolutionSummary.Trim();
            t.ResolvedAt = Now;
        }
        if (to == TicketStatus.Closed) t.ClosedAt = Now;
        if (from == TicketStatus.Resolved && to == TicketStatus.InProgress)
        {
            t.ResolvedAt = null;
            t.ReopenCount++;
        }

        // Moving work forward without an owner makes the acting technician the owner.
        if (t.AssigneeId is null && to is TicketStatus.Assigned or TicketStatus.InProgress)
        {
            t.AssigneeId = actor.Id;
            t.AssignedAt = Now;
        }

        t.Status = to;
        if (to != TicketStatus.Assigned) t.FirstResponseAt ??= Now;
        Touch(t);

        var note = to == TicketStatus.Resolved ? $"Resolution: {t.ResolutionSummary}{Suffix(req.Note)}" : req.Note?.Trim();
        AddUpdate(t, actor.Id, TicketUpdateType.StatusChange, from, to, note);
        audit.Record(actor.Id, "ticket.status", "Ticket", t.Id, new { from, to });

        // إذا التذكرة على جهاز معين، الحل يتسجل تلقائياً في سجل صيانة الجهاز
        if (to == TicketStatus.Resolved && t.Asset is not null)
        {
            db.MaintenanceRecords.Add(new MaintenanceRecord
            {
                AssetId = t.Asset.Id, TicketId = t.Id, PerformedById = actor.Id, PerformedAt = Now,
                Description = $"{t.Number}: {t.ResolutionSummary}",
            });
        }

        var message = to == TicketStatus.Resolved
            ? "Your issue was marked resolved. Please confirm closure and rate the service, or reopen it if the problem persists."
            : $"Status changed from {from} to {to}.";
        notify.Notify(t.RequesterId, $"Ticket {t.Number}: {to}", message, TicketLink(t.Id));

        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    public async Task<TicketDetailDto> FlagKnowledgeCandidateAsync(Actor actor, int id, bool flag)
    {
        RequireTechnical(actor);
        var t = await LoadForUpdateAsync(id);
        t.KnowledgeCandidate = flag;
        audit.Record(actor.Id, "ticket.kb_candidate", "Ticket", t.Id, new { flag });
        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    // ---------- Shared actions ----------

    public async Task<TicketDetailDto> AddNoteAsync(Actor actor, int id, AddNoteRequest req)
    {
        var t = await LoadForUpdateAsync(id);
        EnsureCanView(actor, t);
        if (t.Status == TicketStatus.Closed) throw AppException.Conflict("Closed tickets cannot receive new notes.");

        AddUpdate(t, actor.Id, TicketUpdateType.Note, null, null, req.Note.Trim());
        if (actor.IsTechnical) t.FirstResponseAt ??= Now;
        Touch(t);
        audit.Record(actor.Id, "ticket.note", "Ticket", t.Id);

        if (actor.IsTechnical)
            notify.Notify(t.RequesterId, $"Update on {t.Number}", Truncate(req.Note, 140), TicketLink(t.Id));
        else if (t.AssigneeId is { } assignee)
            notify.Notify(assignee, $"Requester replied on {t.Number}", Truncate(req.Note, 140), TicketLink(t.Id));

        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    public async Task<TicketDetailDto> AddAttachmentsAsync(Actor actor, int id, IReadOnlyList<IFormFile> files)
    {
        var t = await LoadForUpdateAsync(id);
        EnsureCanView(actor, t);
        if (t.Status == TicketStatus.Closed) throw AppException.Conflict("Closed tickets cannot receive attachments.");
        if (files.Count == 0) throw AppException.BadRequest("No files were uploaded.");

        var existing = await db.TicketAttachments.CountAsync(a => a.TicketId == id);
        var max = storage.Options.MaxFilesPerTicket;
        if (existing + files.Count > max)
            throw AppException.BadRequest($"A ticket may carry at most {max} attachments ({existing} already attached).");

        foreach (var f in files) storage.Validate(f); // validate all before writing any
        var saved = new List<StoredFile>();
        try
        {
            foreach (var f in files) saved.Add(await storage.SaveAsync(f));
            foreach (var s in saved)
            {
                db.TicketAttachments.Add(new TicketAttachment
                {
                    TicketId = id, OriginalFileName = s.OriginalName, StoredFileName = s.StoredName,
                    ContentType = s.ContentType, SizeBytes = s.Size, UploadedById = actor.Id, UploadedAt = Now,
                });
            }
            AddUpdate(t, actor.Id, TicketUpdateType.Attachment, null, null,
                $"Attached {string.Join(", ", saved.Select(s => s.OriginalName))}.");
            Touch(t);
            audit.Record(actor.Id, "ticket.attach", "Ticket", t.Id, new { files = saved.Select(s => s.OriginalName) });
            await db.SaveChangesAsync();
        }
        catch
        {
            foreach (var s in saved) storage.TryDelete(s.StoredName);
            throw;
        }
        return await GetAsync(actor, id);
    }

    public async Task<(TicketAttachment Meta, Stream Content)> OpenAttachmentAsync(Actor actor, int ticketId, int attachmentId)
    {
        var t = await db.Tickets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == ticketId) ?? throw AppException.NotFound("Ticket");
        EnsureCanView(actor, t);
        var a = await db.TicketAttachments.AsNoTracking().FirstOrDefaultAsync(x => x.Id == attachmentId && x.TicketId == ticketId)
                ?? throw AppException.NotFound("Attachment");
        return (a, storage.Open(a.StoredFileName));
    }

    // ---------- Requester actions ----------

    // التذكرة ما تنقفل نهائياً إلا لما صاحبها يأكد إن المشكلة انحلت، أو يقدر يرجّعها (Reopen) إذا ما انحلت
    public async Task<TicketDetailDto> ConfirmClosureAsync(Actor actor, int id)
    {
        var t = await LoadForUpdateAsync(id);
        EnsureRequester(actor, t);
        if (t.Status != TicketStatus.Resolved) throw AppException.Conflict("Only resolved tickets can be confirmed as closed.");
        Close(t, actor.Id, "Requester confirmed the resolution.");
        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    public async Task<TicketDetailDto> ReopenAsync(Actor actor, int id, ReopenRequest req)
    {
        var t = await LoadForUpdateAsync(id);
        EnsureRequester(actor, t);
        if (t.Status != TicketStatus.Resolved) throw AppException.Conflict("Only resolved tickets can be reopened.");

        var to = t.AssigneeId is null ? TicketStatus.New : TicketStatus.InProgress;
        AddUpdate(t, actor.Id, TicketUpdateType.Reopened, t.Status, to, req.Reason.Trim());
        t.Status = to;
        t.ResolvedAt = null;
        t.ReopenCount++;
        Touch(t);
        audit.Record(actor.Id, "ticket.reopen", "Ticket", t.Id, new { reason = req.Reason });
        if (t.AssigneeId is { } assignee)
            notify.Notify(assignee, $"Ticket {t.Number} reopened", Truncate(req.Reason, 140), TicketLink(t.Id));

        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    /// <summary>Rate the service (FR14). Rating a resolved ticket also confirms its closure.</summary>
    public async Task<TicketDetailDto> SubmitFeedbackAsync(Actor actor, int id, FeedbackRequest req)
    {
        var t = await LoadForUpdateAsync(id);
        EnsureRequester(actor, t);
        if (t.Status is not (TicketStatus.Resolved or TicketStatus.Closed))
            throw AppException.Conflict("Feedback can be given once the ticket is resolved.");
        if (await db.TicketFeedback.AnyAsync(f => f.TicketId == id))
            throw AppException.Conflict("Feedback was already submitted for this ticket.");

        db.TicketFeedback.Add(new TicketFeedback { TicketId = id, Rating = req.Rating, Comment = req.Comment?.Trim(), CreatedAt = Now });
        AddUpdate(t, actor.Id, TicketUpdateType.Feedback, null, null, $"Rated {req.Rating}/5." + Suffix(req.Comment));
        audit.Record(actor.Id, "ticket.feedback", "Ticket", t.Id, new { req.Rating });
        if (t.Status == TicketStatus.Resolved) Close(t, actor.Id, "Closed after requester feedback.");
        if (t.AssigneeId is { } assignee)
            notify.Notify(assignee, $"Feedback on {t.Number}", $"Rated {req.Rating}/5.", TicketLink(t.Id));

        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    // ---------- Helpers ----------

    private void Close(Ticket t, int actorId, string note)
    {
        AddUpdate(t, actorId, TicketUpdateType.StatusChange, t.Status, TicketStatus.Closed, note);
        t.Status = TicketStatus.Closed;
        t.ClosedAt = Now;
        Touch(t);
        audit.Record(actorId, "ticket.close", "Ticket", t.Id);
        if (t.AssigneeId is { } assignee && assignee != actorId)
            notify.Notify(assignee, $"Ticket {t.Number} closed", note, TicketLink(t.Id));
    }

    private async Task<Ticket> LoadForUpdateAsync(int id) =>
        await db.Tickets.Include(t => t.Asset).FirstOrDefaultAsync(t => t.Id == id) ?? throw AppException.NotFound("Ticket");

    private void AddUpdate(Ticket t, int authorId, TicketUpdateType type, TicketStatus? from, TicketStatus? to, string? note) =>
        db.TicketUpdates.Add(new TicketUpdate
        {
            TicketId = t.Id, AuthorId = authorId, Type = type, FromStatus = from, ToStatus = to,
            Note = string.IsNullOrWhiteSpace(note) ? null : note, CreatedAt = Now,
        });

    private void Touch(Ticket t) => t.UpdatedAt = Now;

    private static void EnsureCanView(Actor actor, Ticket t)
    {
        if (!actor.IsTechnical && t.RequesterId != actor.Id) throw AppException.NotFound("Ticket");
    }

    private static void EnsureRequester(Actor actor, Ticket t)
    {
        if (t.RequesterId != actor.Id)
        {
            if (actor.IsTechnical) throw AppException.Forbidden("Only the requester can perform this action.");
            throw AppException.NotFound("Ticket");
        }
    }

    private static void RequireTechnical(Actor actor)
    {
        if (!actor.IsTechnical) throw AppException.Forbidden();
    }

    private Task<List<int>> TechnicalStaffIdsAsync() =>
        db.Users.Where(u => u.Role == UserRole.TechnicalStaff && u.IsActive).Select(u => u.Id).ToListAsync();

    private TicketSummaryDto ToSummary(Ticket t) => new(
        t.Id, t.Number, t.Title, t.Category.ToString(), t.Priority.ToString(), t.Status.ToString(),
        new PersonRef(t.Requester.Id, t.Requester.FullName),
        t.Assignee is null ? null : new PersonRef(t.Assignee.Id, t.Assignee.FullName),
        t.Facility is null ? null : new PlaceRef(t.Facility.Id, t.Facility.Code, t.Facility.Name),
        t.Asset is null ? null : new AssetRef(t.Asset.Id, t.Asset.Tag, t.Asset.Name),
        sla.Evaluate(t, Now).ToString(), t.CreatedAt, t.UpdatedAt, t.ResolutionDueAt, t.Attachments.Count);

    private static AttachmentDto ToDto(TicketAttachment a) =>
        new(a.Id, a.OriginalFileName, a.ContentType, a.SizeBytes, AttachmentStorage.IsImage(a.ContentType), a.UploadedAt);

    public static string TicketLink(int id) => $"#/tickets/{id}";
    private static string Suffix(string? note) => string.IsNullOrWhiteSpace(note) ? "" : $" — {note.Trim()}";
    private static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";

    public static string SerializeDraft(object draft) => JsonSerializer.Serialize(draft);
}
