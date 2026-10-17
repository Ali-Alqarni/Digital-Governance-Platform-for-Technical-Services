using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Dgp.Api.Data;
using Dgp.Api.Domain;
using Dgp.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dgp.Api.Services;

public class ArticleRequest
{
    [Required, StringLength(200, MinimumLength = 5)] public string Title { get; set; } = "";
    [Required, StringLength(500, MinimumLength = 3)] public string SymptomKeywords { get; set; } = "";
    [Required, StringLength(8000, MinimumLength = 10)] public string Steps { get; set; } = "";
    [Required] public TicketCategory? Category { get; set; }
    public int? SourceTicketId { get; set; }
}

public record ArticleDto(
    int Id, string Title, string Category, IReadOnlyList<string> Keywords, IReadOnlyList<string> Steps,
    int Version, bool IsRetired, int HelpfulCount, int NotHelpfulCount, PersonRef Author, int? SourceTicketId,
    DateTime LastReviewedAt);

public record ScoredArticle(KnowledgeArticle Article, double Score);

/// <summary>
/// Knowledge base behind the chatbot (report 2.3.4). Technical staff add, update and retire articles;
/// retrieval is keyword-based so the chatbot only ever suggests documented, reviewed fixes.
/// </summary>
public partial class KnowledgeBaseService(AppDbContext db, AuditService audit, TimeProvider clock)
{
    private static readonly HashSet<string> StopWords =
    [
        "the", "a", "an", "is", "are", "was", "it", "my", "i", "to", "of", "in", "on", "and", "or", "not", "no",
        "for", "with", "this", "that", "can", "cant", "cannot", "dont", "doesnt", "does", "do", "be", "at", "me",
        "have", "has", "but", "when", "what", "how", "any", "there", "from", "please", "help", "keeps", "keep",
        "في", "من", "على", "ما", "لا", "عن", "مع", "هذا", "هذه",
    ];

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex WordRegex();

    public static IReadOnlyList<string> Tokenize(string text) =>
        WordRegex().Matches(text.ToLowerInvariant())
            .Select(m => Stem(m.Value))
            .Where(w => w.Length > 1 && !StopWords.Contains(w))
            .Distinct()
            .ToList();

    // Deliberately light stemming: queries and articles are stemmed the same way, so consistency matters more than linguistics.
    private static string Stem(string w) =>
        w.Length > 5 && w.EndsWith("ing") ? w[..^3] :
        w.Length > 4 && w.EndsWith("ies") ? w[..^3] + "y" :
        w.Length > 3 && w.EndsWith('s') && !w.EndsWith("ss") ? w[..^1] : w;

    /// <summary>Ranks active articles against a symptom description. The KB is small, so ranking runs in memory.</summary>
    public async Task<IReadOnlyList<ScoredArticle>> SearchAsync(string text, TicketCategory? category, IReadOnlyCollection<int> exclude, int take = 3)
    {
        var terms = Tokenize(text);
        var articles = await db.KnowledgeArticles.AsNoTracking().Where(a => !a.IsRetired).ToListAsync();

        return articles
            .Where(a => !exclude.Contains(a.Id))
            .Select(a => (Article: a, Relevance: Relevance(a, terms, category)))
            // The threshold applies to relevance alone, so popularity can never surface an unrelated fix.
            .Where(x => x.Relevance >= MinRelevance)
            .Select(x => new ScoredArticle(x.Article, x.Relevance + HelpfulnessBonus(x.Article)))
            .OrderByDescending(s => s.Score)
            .ThenByDescending(s => s.Article.HelpfulCount - s.Article.NotHelpfulCount)
            .Take(take)
            .ToList();
    }

    /// <summary>At least one symptom-keyword or title hit (or several hits in the steps) is needed to suggest an article.</summary>
    private const double MinRelevance = 2;

    private static double Relevance(KnowledgeArticle a, IReadOnlyList<string> terms, TicketCategory? category)
    {
        var keywords = Tokenize(a.SymptomKeywords).ToHashSet();
        var title = Tokenize(a.Title).ToHashSet();
        var steps = Tokenize(a.Steps).ToHashSet();

        double score = 0;
        foreach (var t in terms)
        {
            if (keywords.Contains(t)) score += 3;
            else if (title.Contains(t)) score += 2;
            else if (steps.Contains(t)) score += 0.5;
        }
        // Category only re-ranks matching articles; it never makes an unmatched article relevant.
        if (score > 0 && category is { } c && a.Category == c) score += 2;
        return score;
    }

    /// <summary>Small nudge (0–1) for articles users confirmed worked, used for ranking only.</summary>
    private static double HelpfulnessBonus(KnowledgeArticle a)
    {
        var votes = a.HelpfulCount + a.NotHelpfulCount;
        return votes == 0 ? 0 : (double)a.HelpfulCount / votes;
    }

    public async Task<IReadOnlyList<ArticleDto>> ListAsync(string? search, TicketCategory? category, bool includeRetired)
    {
        var q = db.KnowledgeArticles.AsNoTracking().Include(a => a.Author).AsQueryable();
        if (!includeRetired) q = q.Where(a => !a.IsRetired);
        if (category is { } c) q = q.Where(a => a.Category == c);
        var list = await q.OrderBy(a => a.Title).ToListAsync();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var ranked = await SearchAsync(search, category, [], take: 50);
            var ids = ranked.Select(r => r.Article.Id).ToList();
            list = list.Where(a => ids.Contains(a.Id)).OrderBy(a => ids.IndexOf(a.Id)).ToList();
        }
        return list.Select(ToDto).ToList();
    }

    public async Task<ArticleDto> GetAsync(int id) =>
        ToDto(await db.KnowledgeArticles.AsNoTracking().Include(a => a.Author).FirstOrDefaultAsync(a => a.Id == id)
              ?? throw AppException.NotFound("Article"));

    public async Task<ArticleDto> CreateAsync(Actor actor, ArticleRequest req)
    {
        RequireTechnical(actor);
        var a = new KnowledgeArticle
        {
            Title = req.Title.Trim(), SymptomKeywords = NormalizeKeywords(req.SymptomKeywords), Steps = req.Steps.Trim(),
            Category = req.Category!.Value, AuthorId = actor.Id, SourceTicketId = req.SourceTicketId,
            CreatedAt = clock.GetUtcNow().UtcDateTime, LastReviewedAt = clock.GetUtcNow().UtcDateTime,
        };
        db.KnowledgeArticles.Add(a);
        if (req.SourceTicketId is { } tid && await db.Tickets.FindAsync(tid) is { } ticket)
            ticket.KnowledgeCandidate = false; // candidate has been turned into an article
        await db.SaveChangesAsync();
        audit.Record(actor.Id, "kb.create", "KnowledgeArticle", a.Id, new { a.Title, req.SourceTicketId });
        await db.SaveChangesAsync();
        return await GetAsync(a.Id);
    }

    public async Task<ArticleDto> UpdateAsync(Actor actor, int id, ArticleRequest req)
    {
        RequireTechnical(actor);
        var a = await db.KnowledgeArticles.FindAsync(id) ?? throw AppException.NotFound("Article");
        a.Title = req.Title.Trim();
        a.SymptomKeywords = NormalizeKeywords(req.SymptomKeywords);
        a.Steps = req.Steps.Trim();
        a.Category = req.Category!.Value;
        a.Version++;
        a.LastReviewedAt = clock.GetUtcNow().UtcDateTime;
        audit.Record(actor.Id, "kb.update", "KnowledgeArticle", a.Id, new { a.Version });
        await db.SaveChangesAsync();
        return await GetAsync(id);
    }

    public async Task<ArticleDto> SetRetiredAsync(Actor actor, int id, bool retired)
    {
        RequireTechnical(actor);
        var a = await db.KnowledgeArticles.FindAsync(id) ?? throw AppException.NotFound("Article");
        a.IsRetired = retired;
        audit.Record(actor.Id, retired ? "kb.retire" : "kb.restore", "KnowledgeArticle", a.Id);
        await db.SaveChangesAsync();
        return await GetAsync(id);
    }

    public static IReadOnlyList<string> SplitSteps(string steps) =>
        steps.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => Regex.Replace(s, @"^\s*(\d+[\.\)]|[-*•])\s*", ""))
            .Where(s => s.Length > 0).ToList();

    private static string NormalizeKeywords(string raw) =>
        string.Join(", ", raw.Split([',', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(k => k.ToLowerInvariant()).Distinct());

    private static ArticleDto ToDto(KnowledgeArticle a) => new(
        a.Id, a.Title, a.Category.ToString(),
        a.SymptomKeywords.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
        SplitSteps(a.Steps), a.Version, a.IsRetired, a.HelpfulCount, a.NotHelpfulCount,
        new PersonRef(a.Author.Id, a.Author.FullName), a.SourceTicketId, a.LastReviewedAt);

    private static void RequireTechnical(Actor actor)
    {
        if (!actor.IsTechnical) throw AppException.Forbidden("Only technical staff maintain the knowledge base.");
    }
}
