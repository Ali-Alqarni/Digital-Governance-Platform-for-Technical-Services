using System.Text.Json;
using Dgp.Api.Data;
using Dgp.Api.Domain;

namespace Dgp.Api.Services;

/// <summary>
/// Records key actions (creation, assignment, updates, booking decisions, closure, QR scans)
/// as required by NFR2. Entries are added to the current unit of work, so they are saved
/// atomically with the change they describe.
/// </summary>
public class AuditService(AppDbContext db, IHttpContextAccessor http)
{
    // أي عملية مهمة في النظام تنادي هذي الدالة: مين سواها، وش سوى، على أي شي، ومتى
    // هذا اللي يخلي النظام "محوكم": كل قرار له أثر يقدر أي أحد يراجعه
    public void Record(int? actorId, string action, string entityType, object? entityId, object? details = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            ActorId = actorId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId?.ToString(),
            Details = details switch
            {
                null => null,
                string s => s,
                _ => JsonSerializer.Serialize(details),
            },
            IpAddress = http.HttpContext?.Connection.RemoteIpAddress?.ToString(),
        });
    }
}

public class NotificationService(AppDbContext db)
{
    public void Notify(int userId, string title, string message, string? link = null)
    {
        db.Notifications.Add(new Notification { UserId = userId, Title = title, Message = message, Link = link });
    }

    public void NotifyMany(IEnumerable<int> userIds, string title, string message, string? link = null)
    {
        foreach (var id in userIds.Distinct())
            Notify(id, title, message, link);
    }
}
