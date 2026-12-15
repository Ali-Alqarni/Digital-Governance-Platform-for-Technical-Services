using Dgp.Api.Domain;
using Microsoft.Extensions.Options;

namespace Dgp.Api.Services;

public class SlaTarget
{
    public int ResponseMinutes { get; set; }
    public int ResolutionMinutes { get; set; }
}

/// <summary>Internally defined service targets per priority (report 2.1.2). Overridable in appsettings "Sla".</summary>
public class SlaOptions
{
    // جدول الـ SLA: لكل أولوية وقت للرد ووقت للحل. مثلاً Critical: رد خلال 30 دقيقة وحل خلال 4 ساعات
    public Dictionary<TicketPriority, SlaTarget> Targets { get; set; } = new()
    {
        [TicketPriority.Critical] = new() { ResponseMinutes = 30, ResolutionMinutes = 4 * 60 },
        [TicketPriority.High] = new() { ResponseMinutes = 60, ResolutionMinutes = 8 * 60 },
        [TicketPriority.Medium] = new() { ResponseMinutes = 4 * 60, ResolutionMinutes = 24 * 60 },
        [TicketPriority.Low] = new() { ResponseMinutes = 8 * 60, ResolutionMinutes = 72 * 60 },
    };

    /// <summary>Fraction of the resolution window after which an open ticket is shown as "AtRisk".</summary>
    public double AtRiskThreshold { get; set; } = 0.75;
}

public enum SlaState { OnTrack, AtRisk, Breached, Met }

public class SlaPolicy(IOptions<SlaOptions> options)
{
    private SlaOptions O => options.Value;

    public void ApplyDueDates(Ticket t)
    {
        var target = O.Targets[t.Priority];
        t.ResponseDueAt = t.CreatedAt.AddMinutes(target.ResponseMinutes);
        t.ResolutionDueAt = t.CreatedAt.AddMinutes(target.ResolutionMinutes);
    }

    // هنا نحسب حالة التذكرة: On track (تمام)، At risk (راح 75% من الوقت)، Breached (تأخرت)، Met (انحلت في وقتها)
    public SlaState Evaluate(Ticket t, DateTime now)
    {
        if (t.ResolvedAt is { } resolved)
            return resolved <= t.ResolutionDueAt ? SlaState.Met : SlaState.Breached;
        if (now > t.ResolutionDueAt || (t.FirstResponseAt is null && now > t.ResponseDueAt))
            return SlaState.Breached;

        var window = (t.ResolutionDueAt - t.CreatedAt).TotalMinutes;
        var elapsed = (now - t.CreatedAt).TotalMinutes;
        return window > 0 && elapsed / window >= O.AtRiskThreshold ? SlaState.AtRisk : SlaState.OnTrack;
    }
}
