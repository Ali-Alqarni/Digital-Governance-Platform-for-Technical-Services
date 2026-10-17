using System.ComponentModel.DataAnnotations;
using Dgp.Api.Data;
using Dgp.Api.Domain;
using Dgp.Api.Infrastructure;
using Dgp.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Dgp.Api.Controllers;

public class LoginRequest
{
    [Required, StringLength(64)] public string Username { get; set; } = "";
    [Required, StringLength(128)] public string Password { get; set; } = "";
}

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService auth, AppDbContext db) : ControllerBase
{
    /// <summary>Authenticate and receive a bearer token (FR1). Rate-limited against password guessing.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public Task<LoginResult> Login(LoginRequest req) => auth.LoginAsync(req.Username, req.Password);

    [HttpGet("me")]
    [Authorize]
    public async Task<UserDto> Me()
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == User.GetUserId())
                   ?? throw AppException.NotFound("User");
        return UserDto.From(user);
    }
}

[ApiController]
[Route("api/users")]
[Authorize(Roles = Roles.Technical)]
public class UsersController(AppDbContext db) : ControllerBase
{
    /// <summary>Technical staff directory, used when assigning tickets.</summary>
    [HttpGet("technicians")]
    public Task<List<PersonRef>> Technicians() =>
        db.Users.AsNoTracking().Where(u => u.Role == UserRole.TechnicalStaff && u.IsActive)
            .OrderBy(u => u.FullName).Select(u => new PersonRef(u.Id, u.FullName)).ToListAsync();
}

[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationsController(AppDbContext db) : ControllerBase
{
    public record NotificationDto(int Id, string Title, string Message, string? Link, bool IsRead, DateTime CreatedAt);
    public record NotificationList(int Unread, IReadOnlyList<NotificationDto> Items);

    [HttpGet]
    public async Task<NotificationList> List([FromQuery] bool unreadOnly = false)
    {
        var uid = User.GetUserId();
        var q = db.Notifications.AsNoTracking().Where(n => n.UserId == uid);
        var unread = await q.CountAsync(n => !n.IsRead);
        if (unreadOnly) q = q.Where(n => !n.IsRead);
        var items = await q.OrderByDescending(n => n.CreatedAt).Take(50)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.Link, n.IsRead, n.CreatedAt)).ToListAsync();
        return new NotificationList(unread, items);
    }

    [HttpPost("{id:int}/read")]
    public async Task<IActionResult> MarkRead(int id)
    {
        var uid = User.GetUserId();
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.UserId == uid) ?? throw AppException.NotFound("Notification");
        n.IsRead = true;
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead()
    {
        var uid = User.GetUserId();
        await db.Notifications.Where(n => n.UserId == uid && !n.IsRead).ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
        return NoContent();
    }
}

[ApiController]
[Route("api/audit")]
[Authorize(Roles = Roles.Technical)]
public class AuditController(AppDbContext db) : ControllerBase
{
    public record AuditDto(long Id, int? ActorId, string? ActorName, string Action, string EntityType, string? EntityId, string? Details, DateTime CreatedAt);

    /// <summary>Read-only view of the audit trail (NFR2).</summary>
    [HttpGet]
    public async Task<IReadOnlyList<AuditDto>> List([FromQuery] string? entityType, [FromQuery] string? entityId, [FromQuery] int take = 100)
    {
        var q = db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(entityType)) q = q.Where(a => a.EntityType == entityType);
        if (!string.IsNullOrWhiteSpace(entityId)) q = q.Where(a => a.EntityId == entityId);
        var rows = await q.OrderByDescending(a => a.Id).Take(Math.Clamp(take, 1, 500)).ToListAsync();
        var names = await db.Users.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.FullName);
        return rows.Select(a => new AuditDto(a.Id, a.ActorId, a.ActorId is { } id && names.TryGetValue(id, out var n) ? n : null,
            a.Action, a.EntityType, a.EntityId, a.Details, a.CreatedAt)).ToList();
    }
}
