using Dgp.Api.Data;
using Dgp.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Dgp.Api.Services;

public record CountItem(string Label, int Count);
public record WeeklyPoint(DateTime WeekStart, int Created, int Resolved);
public record TechnicianLoad(int Id, string FullName, int Open, int ResolvedInPeriod, double? AvgResolutionHours, double? AvgRating);
public record RecurringAsset(int Id, string Tag, string Name, string Facility, int Tickets);
public record FacilityImpact(int Id, string Code, string Name, string Readiness, int Tickets);

public record DashboardDto(
    DateTime From, DateTime To,
    int TicketsCreated, int OpenTickets, int ResolvedInPeriod,
    double? AvgFirstResponseMinutes, double? MttrHours, double? SlaCompliancePercent, double? ReopenRatePercent,
    double? AvgRating, int FeedbackCount,
    IReadOnlyList<CountItem> ByStatus, IReadOnlyList<CountItem> ByCategory, IReadOnlyList<CountItem> ByPriority,
    IReadOnlyList<CountItem> BacklogAging, IReadOnlyList<WeeklyPoint> Weekly,
    IReadOnlyList<TechnicianLoad> Workload, IReadOnlyList<RecurringAsset> RecurringAssets, IReadOnlyList<FacilityImpact> TopFacilities,
    int BookingsRequested, int BookingsApproved, int BookingsRejected, int ConflictAttempts, double? BookingUtilizationPercent,
    int ChatSessions, int ChatResolved, int ChatEscalated, double? DeflectionRatePercent,
    int FacilitiesNotReady, int QrScans);

/// <summary>
/// Dashboards generated directly from operational records (FR22, report 2.1.2 and 2.1.5).
/// Data volumes for one unit are modest, so aggregation happens in memory after a filtered load.
/// </summary>
public class ReportService(AppDbContext db, SlaPolicy sla, TimeProvider clock)
{
    public async Task<DashboardDto> DashboardAsync(DateTime? from, DateTime? to)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var end = to?.ToUniversalTime() ?? now;
        var start = from?.ToUniversalTime() ?? end.AddDays(-30);

        var tickets = await db.Tickets.AsNoTracking().Include(t => t.Feedback)
            .Where(t => t.CreatedAt < end && (t.CreatedAt >= start || (t.Status != TicketStatus.Closed && t.Status != TicketStatus.Resolved) || t.ResolvedAt >= start))
            .ToListAsync();
        var created = tickets.Where(t => t.CreatedAt >= start).ToList();
        var open = tickets.Where(t => t.Status is not (TicketStatus.Resolved or TicketStatus.Closed)).ToList();
        var resolved = tickets.Where(t => t.ResolvedAt >= start && t.ResolvedAt < end).ToList();

        double? Avg(IEnumerable<double> xs) { var l = xs.ToList(); return l.Count == 0 ? null : Math.Round(l.Average(), 1); }
        double? Pct(int part, int whole) => whole == 0 ? null : Math.Round(100.0 * part / whole, 1);

        var firstResponse = Avg(created.Where(t => t.FirstResponseAt is not null).Select(t => (t.FirstResponseAt!.Value - t.CreatedAt).TotalMinutes));
        var mttr = Avg(resolved.Select(t => (t.ResolvedAt!.Value - t.CreatedAt).TotalHours));
        var slaMet = resolved.Count(t => sla.Evaluate(t, now) == SlaState.Met);
        var feedback = tickets.Where(t => t.Feedback is not null && t.Feedback.CreatedAt >= start).Select(t => t.Feedback!).ToList();

        var aging = new[]
        {
            new CountItem("< 1 day", open.Count(t => now - t.CreatedAt < TimeSpan.FromDays(1))),
            new CountItem("1–3 days", open.Count(t => now - t.CreatedAt >= TimeSpan.FromDays(1) && now - t.CreatedAt < TimeSpan.FromDays(3))),
            new CountItem("3–7 days", open.Count(t => now - t.CreatedAt >= TimeSpan.FromDays(3) && now - t.CreatedAt < TimeSpan.FromDays(7))),
            new CountItem("> 7 days", open.Count(t => now - t.CreatedAt >= TimeSpan.FromDays(7))),
        };

        var weekly = new List<WeeklyPoint>();
        var weekStart = start.Date.AddDays(-(((int)start.DayOfWeek + 1) % 7)); // weeks start on Saturday in KSA
        for (var w = weekStart; w < end; w = w.AddDays(7))
        {
            var we = w.AddDays(7);
            weekly.Add(new WeeklyPoint(w, created.Count(t => t.CreatedAt >= w && t.CreatedAt < we), resolved.Count(t => t.ResolvedAt >= w && t.ResolvedAt < we)));
        }

        var techs = await db.Users.AsNoTracking().Where(u => u.Role == UserRole.TechnicalStaff && u.IsActive).ToListAsync();
        var workload = techs.Select(u =>
        {
            var mineResolved = resolved.Where(t => t.AssigneeId == u.Id).ToList();
            var ratings = tickets.Where(t => t.AssigneeId == u.Id && t.Feedback is not null).Select(t => (double)t.Feedback!.Rating);
            return new TechnicianLoad(u.Id, u.FullName, open.Count(t => t.AssigneeId == u.Id), mineResolved.Count,
                Avg(mineResolved.Select(t => (t.ResolvedAt!.Value - t.CreatedAt).TotalHours)), Avg(ratings));
        }).OrderByDescending(x => x.Open).ToList();

        var assetCounts = created.Where(t => t.AssetId is not null).GroupBy(t => t.AssetId!.Value)
            .Where(g => g.Count() >= 2).OrderByDescending(g => g.Count()).Take(10).ToDictionary(g => g.Key, g => g.Count());
        var assetIds = assetCounts.Keys.ToList();
        var assets = await db.Assets.AsNoTracking().Include(a => a.Facility).Where(a => assetIds.Contains(a.Id)).ToListAsync();
        var recurring = assets.Select(a => new RecurringAsset(a.Id, a.Tag, a.Name, a.Facility.Code, assetCounts[a.Id]))
            .OrderByDescending(a => a.Tickets).ToList();

        var facilityCounts = created.Where(t => t.FacilityId is not null).GroupBy(t => t.FacilityId!.Value)
            .OrderByDescending(g => g.Count()).Take(8).ToDictionary(g => g.Key, g => g.Count());
        var facilities = await db.Facilities.AsNoTracking().ToListAsync();
        var topFacilities = facilities.Where(f => facilityCounts.ContainsKey(f.Id))
            .Select(f => new FacilityImpact(f.Id, f.Code, f.Name, f.Readiness.ToString(), facilityCounts[f.Id]))
            .OrderByDescending(f => f.Tickets).ToList();

        var bookings = await db.Bookings.AsNoTracking().Where(b => b.CreatedAt >= start && b.CreatedAt < end).ToListAsync();
        var conflicts = await db.AuditLogs.AsNoTracking().CountAsync(a => a.Action == "booking.conflict" && a.CreatedAt >= start && a.CreatedAt < end);
        var approvedInWindow = await db.Bookings.AsNoTracking()
            .Where(b => b.Status == BookingStatus.Approved && b.StartAt < end && b.EndAt > start).ToListAsync();
        var bookable = facilities.Count(f => f.IsBookable);
        // Utilization against teaching hours: 10 hours/day, Sunday–Thursday.
        var teachingHours = Enumerable.Range(0, Math.Max(0, (int)(end.Date - start.Date).TotalDays))
            .Select(d => start.Date.AddDays(d)).Count(d => d.DayOfWeek is not (DayOfWeek.Friday or DayOfWeek.Saturday)) * 10.0 * bookable;
        var bookedHours = approvedInWindow.Sum(b => (Min(b.EndAt, end) - Max(b.StartAt, start)).TotalHours);

        var chats = await db.ChatbotSessions.AsNoTracking().Where(s => s.StartedAt >= start && s.StartedAt < end).ToListAsync();
        var chatResolved = chats.Count(c => c.Outcome == ChatbotOutcome.Resolved);
        var chatEscalated = chats.Count(c => c.Outcome == ChatbotOutcome.Escalated);

        return new DashboardDto(
            start, end, created.Count, open.Count, resolved.Count,
            firstResponse, mttr, Pct(slaMet, resolved.Count), Pct(resolved.Count(t => t.ReopenCount > 0), resolved.Count),
            Avg(feedback.Select(f => (double)f.Rating)), feedback.Count,
            Group(open.Concat(tickets.Where(t => t.Status is TicketStatus.Resolved or TicketStatus.Closed && t.CreatedAt >= start)).Distinct(), t => t.Status.ToString()),
            Group(created, t => t.Category.ToString()), Group(created, t => t.Priority.ToString()),
            aging, weekly, workload, recurring, topFacilities,
            bookings.Count, bookings.Count(b => b.Status == BookingStatus.Approved), bookings.Count(b => b.Status == BookingStatus.Rejected),
            conflicts, teachingHours > 0 ? Math.Round(100 * bookedHours / teachingHours, 1) : null,
            chats.Count, chatResolved, chatEscalated, Pct(chatResolved, chatResolved + chatEscalated),
            facilities.Count(f => f.Readiness == ReadinessStatus.NotReady),
            await db.QrScanLogs.CountAsync(s => s.ScannedAt >= start && s.ScannedAt < end));
    }

    private static IReadOnlyList<CountItem> Group(IEnumerable<Ticket> tickets, Func<Ticket, string> key) =>
        tickets.GroupBy(key).Select(g => new CountItem(g.Key, g.Count())).OrderByDescending(c => c.Count).ToList();

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
}
