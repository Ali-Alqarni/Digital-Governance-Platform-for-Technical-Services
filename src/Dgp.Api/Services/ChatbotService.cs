using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json;
using Dgp.Api.Data;
using Dgp.Api.Domain;
using Dgp.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dgp.Api.Services;

public class StartChatRequest
{
    public TicketCategory? Category { get; set; }
    /// <summary>QR code scanned before opening the chat, so the bot knows the device and room.</summary>
    public string? QrCode { get; set; }
}

public class ChatMessageRequest
{
    [Required, StringLength(2000, MinimumLength = 1)] public string Message { get; set; } = "";
}

public class ChatFeedbackRequest
{
    [Required] public bool? Solved { get; set; }
}

public record SuggestedArticleDto(int Id, string Title, IReadOnlyList<string> Steps);

public record ChatMessageDto(int Id, string Sender, string Content, int? ArticleId, DateTime CreatedAt);

public record ChatSessionDto(
    Guid Id, string Outcome, string? Category, PlaceRef? Facility, AssetRef? Asset,
    IReadOnlyList<ChatMessageDto> Messages, SuggestedArticleDto? CurrentArticle, bool AwaitingFeedback, bool AiPowered, int? TicketId);

/// <summary>Pre-filled ticket built from the conversation (FR28). The user reviews it and submits once.</summary>
public record TicketDraftDto(
    string Title, string Description, string Category, string Priority, int? FacilityId, int? AssetId, Guid ChatbotSessionId);

/// <summary>
/// AI troubleshooting flow (report 4.4.2): describe the problem → retrieve KB articles → guided steps →
/// resolved (no ticket) or escalated into a pre-filled ticket carrying the full transcript.
/// </summary>
public class ChatbotService(
    AppDbContext db, KnowledgeBaseService kb, ILlmClient llm, QrService qr, AuditService audit, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<ChatSessionDto> StartAsync(Actor actor, StartChatRequest req)
    {
        var session = new ChatbotSession { UserId = actor.Id, Category = req.Category, StartedAt = Now };
        if (!string.IsNullOrWhiteSpace(req.QrCode))
        {
            var resolved = await qr.ResolveAsync(req.QrCode, actor.Id);
            session.AssetId = resolved.AssetId;
            session.FacilityId = resolved.FacilityId;
        }
        db.ChatbotSessions.Add(session);

        var where = await DescribeLocationAsync(session);
        var greeting = where is null
            ? "Hi! I'm the TEU support assistant. Describe the problem in a sentence or two — for example \"Wi-Fi keeps disconnecting in lab 2\" — and I'll walk you through known fixes."
            : $"Hi! I see you're reporting about {where}. What's going wrong with it?";
        AddMessage(session, ChatSender.Bot, greeting, null);

        audit.Record(actor.Id, "chatbot.start", "ChatbotSession", session.Id, new { session.Category, session.AssetId });
        await db.SaveChangesAsync();
        return await GetAsync(actor, session.Id);
    }

    public async Task<ChatSessionDto> SendAsync(Actor actor, Guid id, ChatMessageRequest req)
    {
        var session = await LoadOpenAsync(actor, id);
        AddMessage(session, ChatSender.User, req.Message.Trim(), null);
        await db.SaveChangesAsync();

        // A new description restarts the search, skipping fixes the user already tried.
        await SuggestNextAsync(session, intro: null);
        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    public async Task<ChatSessionDto> FeedbackAsync(Actor actor, Guid id, ChatFeedbackRequest req)
    {
        var session = await LoadOpenAsync(actor, id);
        if (session.CurrentArticleId is not { } articleId)
            throw AppException.Conflict("There is no suggested fix to give feedback on yet.");

        var article = await db.KnowledgeArticles.FindAsync(articleId);
        // إذا المستخدم ضغط "Yes, it's fixed": المشكلة انحلت بدون تذكرة، ونزيد عداد فائدة المقالة
        // وإذا ضغط "No, still broken" نروح للـ else ونقترح الحل اللي بعده
        if (req.Solved == true)
        {
            if (article is not null) article.HelpfulCount++;
            session.Outcome = ChatbotOutcome.Resolved;
            session.EndedAt = Now;
            AddMessage(session, ChatSender.User, "That fixed it.", null);
            AddMessage(session, ChatSender.Bot, "Great — glad it's working! No ticket was needed. You can start a new chat any time.", null);
            audit.Record(actor.Id, "chatbot.resolved", "ChatbotSession", session.Id, new { articleId });
        }
        else
        {
            if (article is not null) article.NotHelpfulCount++;
            AddMessage(session, ChatSender.User, "That didn't fix it.", null);
            session.CurrentArticleId = null;
            await db.SaveChangesAsync();
            await SuggestNextAsync(session, intro: "Sorry that didn't help. Let's try something else.");
        }

        await db.SaveChangesAsync();
        return await GetAsync(actor, id);
    }

    /// <summary>Packages everything learned in the chat into a ticket draft; the ticket itself is created on submit.</summary>
    // هنا يشتغل لما المستخدم يضغط Create ticket من الشات
    // البوت يجهز مسودة تذكرة فيها وصف المشكلة والجهاز والحلول اللي ما نفعت، عشان الفني ما يعيد نفس الأسئلة
    public async Task<TicketDraftDto> EscalateAsync(Actor actor, Guid id)
    {
        var session = await db.ChatbotSessions.Include(s => s.Messages)
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == actor.Id) ?? throw AppException.NotFound("Chat session");
        if (session.Outcome == ChatbotOutcome.Resolved) throw AppException.Conflict("This chat was already resolved.");
        if (await db.Tickets.AnyAsync(t => t.ChatbotSessionId == id)) throw AppException.Conflict("A ticket was already created from this chat.");

        var userLines = session.Messages.Where(m => m.Sender == ChatSender.User && !IsCannedFeedback(m.Content))
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id).Select(m => m.Content).ToList();
        if (userLines.Count == 0) throw AppException.BadRequest("Describe the problem before creating a ticket.");

        var triedIds = ParseIds(session.TriedArticleIds);
        var tried = await db.KnowledgeArticles.AsNoTracking().Where(a => triedIds.Contains(a.Id)).ToListAsync();
        var category = session.Category ?? tried.FirstOrDefault()?.Category ?? GuessCategory(string.Join(" ", userLines));
        var where = await DescribeLocationAsync(session);

        var description = new StringBuilder();
        description.AppendLine("Problem described to the support assistant:");
        foreach (var line in userLines) description.AppendLine($"- {line}");
        if (where is not null) description.AppendLine().AppendLine($"Location/equipment: {where}");
        if (tried.Count > 0)
        {
            description.AppendLine().AppendLine("Fixes already tried (did not resolve the issue):");
            foreach (var a in tried) description.AppendLine($"- {a.Title}");
        }

        var first = userLines[0];
        var draft = new TicketDraftDto(
            Title: first.Length <= 80 ? first : first[..77] + "...",
            Description: description.ToString().Trim(),
            Category: category.ToString(),
            Priority: GuessPriority(string.Join(" ", userLines)).ToString(),
            FacilityId: session.FacilityId, AssetId: session.AssetId, ChatbotSessionId: session.Id);

        session.EscalationContextJson = JsonSerializer.Serialize(draft);
        AddMessage(session, ChatSender.Bot, "I've prepared a ticket with everything we discussed. Review it, attach a photo if you can, and submit.", null);
        audit.Record(actor.Id, "chatbot.escalate", "ChatbotSession", session.Id, new { category });
        await db.SaveChangesAsync();
        return draft;
    }

    public async Task<ChatSessionDto> GetAsync(Actor actor, Guid id)
    {
        var s = await db.ChatbotSessions.AsNoTracking().Include(x => x.Messages)
            .FirstOrDefaultAsync(x => x.Id == id) ?? throw AppException.NotFound("Chat session");
        if (s.UserId != actor.Id && !actor.IsTechnical) throw AppException.NotFound("Chat session");

        SuggestedArticleDto? current = null;
        if (s.CurrentArticleId is { } aid && await db.KnowledgeArticles.AsNoTracking().FirstOrDefaultAsync(a => a.Id == aid) is { } art)
            current = new SuggestedArticleDto(art.Id, art.Title, KnowledgeBaseService.SplitSteps(art.Steps));

        var facility = s.FacilityId is { } fid
            ? await db.Facilities.AsNoTracking().Where(f => f.Id == fid).Select(f => new PlaceRef(f.Id, f.Code, f.Name)).FirstOrDefaultAsync()
            : null;
        var asset = s.AssetId is { } assetId
            ? await db.Assets.AsNoTracking().Where(a => a.Id == assetId).Select(a => new AssetRef(a.Id, a.Tag, a.Name)).FirstOrDefaultAsync()
            : null;
        var ticketId = await db.Tickets.Where(t => t.ChatbotSessionId == id).Select(t => (int?)t.Id).FirstOrDefaultAsync();

        return new ChatSessionDto(
            s.Id, s.Outcome.ToString(), s.Category?.ToString(), facility, asset,
            s.Messages.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                .Select(m => new ChatMessageDto(m.Id, m.Sender.ToString(), m.Content, m.ArticleId, m.CreatedAt)).ToList(),
            current, current is not null && s.Outcome == ChatbotOutcome.Open, llm.IsAvailable, ticketId);
    }

    // ---------- Internals ----------

    private async Task SuggestNextAsync(ChatbotSession session, string? intro)
    {
        var messages = await db.ChatbotMessages.Where(m => m.SessionId == session.Id)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id).ToListAsync();
        var symptoms = string.Join(" ", messages.Where(m => m.Sender == ChatSender.User && !IsCannedFeedback(m.Content)).Select(m => m.Content));
        var assetCategory = session.AssetId is { } aid ? (await db.Assets.FindAsync(aid))?.Category : null;
        var tried = ParseIds(session.TriedArticleIds);

        // هنا البوت يدور في قاعدة المعرفة (Knowledge Base) على أنسب حل للمشكلة، ويتجاهل الحلول اللي جربها المستخدم قبل
        var best = (await kb.SearchAsync(symptoms, session.Category ?? assetCategory, tried, take: 1)).FirstOrDefault()?.Article;
        session.CurrentArticleId = best?.Id;
        if (best is not null)
            session.TriedArticleIds = string.Join(",", tried.Append(best.Id));

        var grounding = best is null ? null : new GroundingArticle(best.Title, KnowledgeBaseService.SplitSteps(best.Steps));
        var conversation = messages.Select(m => new ChatTurn(m.Sender == ChatSender.User, m.Content)).ToList();
        // الذكاء الاصطناعي يصيغ الرد، لكن لازم يعتمد على المقالة اللي لقيناها (Grounding) عشان ما يألّف حلول من عنده
        var reply = await llm.ReplyAsync(conversation, grounding, await DescribeLocationAsync(session));
        // إذا الذكاء الاصطناعي مو متوفر (ما فيه نت أو ما فيه API key)، نرد برد جاهز من نفس المقالة، فالبوت ما يوقف
        reply ??= TemplateReply(grounding, tried.Count > 0);
        if (intro is not null && !reply.StartsWith(intro, StringComparison.Ordinal)) reply = $"{intro}\n\n{reply}";

        AddMessage(session, ChatSender.Bot, reply, best?.Id);
    }

    private static string TemplateReply(GroundingArticle? article, bool triedBefore)
    {
        if (article is null)
        {
            return triedBefore
                ? "I've run out of documented fixes for this problem. Tap \"Create ticket\" and I'll pass everything we covered to a technician."
                : "I couldn't find a documented fix for that. Could you add a detail (which room, which device, any error message)? Or tap \"Create ticket\" to send it to a technician.";
        }
        var sb = new StringBuilder($"This looks like: {article.Title}. Please try these steps:\n");
        for (var i = 0; i < article.Steps.Count; i++) sb.AppendLine($"{i + 1}. {article.Steps[i]}");
        sb.Append("Did that fix it?");
        return sb.ToString();
    }

    private async Task<string?> DescribeLocationAsync(ChatbotSession s)
    {
        if (s.AssetId is { } aid && await db.Assets.AsNoTracking().Include(a => a.Facility).FirstOrDefaultAsync(a => a.Id == aid) is { } asset)
            return $"{asset.Name} ({asset.Tag}) in {asset.Facility.Name}";
        if (s.FacilityId is { } fid && await db.Facilities.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fid) is { } f)
            return f.Name;
        return null;
    }

    private async Task<ChatbotSession> LoadOpenAsync(Actor actor, Guid id)
    {
        var s = await db.ChatbotSessions.FirstOrDefaultAsync(x => x.Id == id && x.UserId == actor.Id)
                ?? throw AppException.NotFound("Chat session");
        if (s.Outcome != ChatbotOutcome.Open) throw AppException.Conflict($"This chat is already {s.Outcome}.");
        return s;
    }

    private void AddMessage(ChatbotSession s, ChatSender sender, string content, int? articleId) =>
        db.ChatbotMessages.Add(new ChatbotMessage { SessionId = s.Id, Sender = sender, Content = content, ArticleId = articleId, CreatedAt = Now });

    private static bool IsCannedFeedback(string content) => content is "That fixed it." or "That didn't fix it.";

    private static List<int> ParseIds(string csv) =>
        csv.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();

    public static TicketCategory GuessCategory(string text)
    {
        var t = text.ToLowerInvariant();
        if (t.Contains("wifi") || t.Contains("wi-fi") || t.Contains("network") || t.Contains("internet") || t.Contains("انترنت") || t.Contains("شبكة")) return TicketCategory.Network;
        if (t.Contains("projector") || t.Contains("hdmi") || t.Contains("screen") || t.Contains("بروجكتر")) return TicketCategory.Projector;
        if (t.Contains("print") || t.Contains("طابعة")) return TicketCategory.Printer;
        if (t.Contains("login") || t.Contains("password") || t.Contains("portal") || t.Contains("دخول")) return TicketCategory.Login;
        if (t.Contains("pc") || t.Contains("computer") || t.Contains("كمبيوتر") || t.Contains("جهاز")) return TicketCategory.LabPC;
        if (t.Contains("software") || t.Contains("install") || t.Contains("برنامج")) return TicketCategory.Software;
        return TicketCategory.Other;
    }

    public static TicketPriority GuessPriority(string text)
    {
        var t = text.ToLowerInvariant();
        if (t.Contains("exam") || t.Contains("whole lab") || t.Contains("entire lab") || t.Contains("all pcs") || t.Contains("اختبار")) return TicketPriority.High;
        if (t.Contains("urgent") || t.Contains("lecture now") || t.Contains("class now") || t.Contains("عاجل")) return TicketPriority.High;
        return TicketPriority.Medium;
    }
}
