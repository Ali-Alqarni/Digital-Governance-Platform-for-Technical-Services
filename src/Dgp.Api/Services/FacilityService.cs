using System.ComponentModel.DataAnnotations;
using Dgp.Api.Data;
using Dgp.Api.Domain;
using Dgp.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dgp.Api.Services;

public class FacilityRequest
{
    [Required, StringLength(32, MinimumLength = 2)] public string Code { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 2)] public string Name { get; set; } = "";
    [Required, StringLength(64)] public string Building { get; set; } = "";
    [Required, StringLength(32)] public string Room { get; set; } = "";
    [Required] public FacilityType? Type { get; set; }
    [Range(0, 2000)] public int Capacity { get; set; }
    public bool IsBookable { get; set; } = true;
}

public class AssetRequest
{
    [Required, StringLength(32, MinimumLength = 2)] public string Tag { get; set; } = "";
    [Required, StringLength(128, MinimumLength = 2)] public string Name { get; set; } = "";
    [Required] public TicketCategory? Category { get; set; }
    [StringLength(64)] public string? SerialNumber { get; set; }
    [Required] public int? FacilityId { get; set; }
}

public class ReadinessRequest
{
    [Required] public ReadinessStatus? Status { get; set; }
    [StringLength(1000)] public string? Note { get; set; }
}

public class MaintenanceRequest
{
    [Required, StringLength(2000, MinimumLength = 5)] public string Description { get; set; } = "";
}

public record FacilityDto(
    int Id, string Code, string Name, string Building, string Room, string Type, int Capacity, bool IsBookable,
    string Readiness, string? ReadinessNote, DateTime ReadinessUpdatedAt, int AssetCount, int OpenTickets);

public record AssetDto(int Id, string Tag, string Name, string Category, string? SerialNumber, PlaceRef Facility, string Readiness, int OpenTickets);

public record ReadinessLogDto(string From, string To, string? Note, PersonRef ChangedBy, DateTime ChangedAt);
public record MaintenanceDto(int Id, string Description, int? TicketId, PersonRef PerformedBy, DateTime PerformedAt);
public record LinkedTicketDto(int Id, string Number, string Title, string Status, string Priority, DateTime CreatedAt);
public record UpcomingBookingDto(int Id, string Number, DateTime StartAt, DateTime EndAt, string Status);

public record FacilityDetailDto(
    FacilityDto Facility, IReadOnlyList<AssetDto> Assets, IReadOnlyList<LinkedTicketDto> RecentTickets,
    IReadOnlyList<UpcomingBookingDto> UpcomingBookings, IReadOnlyList<ReadinessLogDto> ReadinessHistory, string? QrCode);

public record AssetDetailDto(
    AssetDto Asset, IReadOnlyList<MaintenanceDto> Maintenance, IReadOnlyList<LinkedTicketDto> Tickets, string? QrCode, string? LastMaintenance);

/// <summary>What a QR scan opens (report 4.4.3).</summary>
public record QrLookupDto(string Code, string EntityType, AssetDetailDto? Asset, FacilityDetailDto? Facility);

/// <summary>Facility and asset registry with readiness tracking (FR26, report 2.1.3).</summary>
public class FacilityService(AppDbContext db, AuditService audit, NotificationService notify, QrService qr, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;


    public async Task<IReadOnlyList<FacilityDto>> ListAsync(bool bookableOnly)
    {
        var q = db.Facilities.AsNoTracking();
        if (bookableOnly) q = q.Where(f => f.IsBookable);
        return await q.OrderBy(f => f.Code).Select(f => new FacilityDto(
            f.Id, f.Code, f.Name, f.Building, f.Room, f.Type.ToString(), f.Capacity, f.IsBookable,
            f.Readiness.ToString(), f.ReadinessNote, f.ReadinessUpdatedAt, f.Assets.Count,
            db.Tickets.Count(t => t.FacilityId == f.Id && t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed)))
            .ToListAsync();
    }

    public async Task<FacilityDetailDto> GetAsync(int id)
    {
        var f = await db.Facilities.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) ?? throw AppException.NotFound("Facility");
        var assets = await AssetQuery(a => a.FacilityId == id).ToListAsync();
        var tickets = await db.Tickets.AsNoTracking().Where(t => t.FacilityId == id)
            .OrderByDescending(t => t.CreatedAt).Take(10)
            .Select(t => new LinkedTicketDto(t.Id, t.Number, t.Title, t.Status.ToString(), t.Priority.ToString(), t.CreatedAt)).ToListAsync();
        var bookings = await db.Bookings.AsNoTracking()
            .Where(b => b.FacilityId == id && b.EndAt > Now && (b.Status == BookingStatus.Approved || b.Status == BookingStatus.Requested))
            .OrderBy(b => b.StartAt).Take(10)
            .Select(b => new UpcomingBookingDto(b.Id, b.Number, b.StartAt, b.EndAt, b.Status.ToString())).ToListAsync();
        var history = await db.FacilityReadinessLogs.AsNoTracking().Where(l => l.FacilityId == id)
            .OrderByDescending(l => l.ChangedAt).Take(20)
            .Select(l => new ReadinessLogDto(l.FromStatus.ToString(), l.ToStatus.ToString(), l.Note,
                new PersonRef(l.ChangedBy.Id, l.ChangedBy.FullName), l.ChangedAt)).ToListAsync();
        var code = await db.QrCodes.Where(q => q.FacilityId == id).Select(q => q.Code).FirstOrDefaultAsync();

        var openCount = await db.Tickets.CountAsync(t => t.FacilityId == id && t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed);
        return new FacilityDetailDto(ToDto(f, assets.Count, openCount), assets, tickets, bookings, history, code);
    }

    public async Task<FacilityDto> CreateAsync(Actor actor, FacilityRequest req)
    {
        RequireTechnical(actor);
        var code = req.Code.Trim().ToUpperInvariant();
        if (await db.Facilities.AnyAsync(f => f.Code == code)) throw AppException.Conflict($"Facility code {code} already exists.");
        var f = new LabFacility
        {
            Code = code, Name = req.Name.Trim(), Building = req.Building.Trim(), Room = req.Room.Trim(),
            Type = req.Type!.Value, Capacity = req.Capacity, IsBookable = req.IsBookable, ReadinessUpdatedAt = Now,
        };
        db.Facilities.Add(f);
        await db.SaveChangesAsync();
        await qr.EnsureForFacilityAsync(f.Id);
        audit.Record(actor.Id, "facility.create", "Facility", f.Id, new { f.Code });
        await db.SaveChangesAsync();
        return ToDto(f, 0, 0);
    }

    public async Task<FacilityDto> UpdateAsync(Actor actor, int id, FacilityRequest req)
    {
        RequireTechnical(actor);
        var f = await db.Facilities.FindAsync(id) ?? throw AppException.NotFound("Facility");
        var code = req.Code.Trim().ToUpperInvariant();
        if (await db.Facilities.AnyAsync(x => x.Code == code && x.Id != id)) throw AppException.Conflict($"Facility code {code} already exists.");
        f.Code = code;
        f.Name = req.Name.Trim();
        f.Building = req.Building.Trim();
        f.Room = req.Room.Trim();
        f.Type = req.Type!.Value;
        f.Capacity = req.Capacity;
        f.IsBookable = req.IsBookable;
        audit.Record(actor.Id, "facility.update", "Facility", f.Id, new { f.Code });
        await db.SaveChangesAsync();
        return (await ListAsync(false)).First(x => x.Id == id);
    }

    /// <summary>
    /// Update readiness (FR26). Marking a facility Not Ready warns the owners of upcoming approved bookings,
    /// which closes the gap between booking and readiness identified in the GP1 findings.
    /// </summary>
    public async Task<FacilityDto> UpdateReadinessAsync(Actor actor, int id, ReadinessRequest req)
    {
        RequireTechnical(actor);
        var f = await db.Facilities.FindAsync(id) ?? throw AppException.NotFound("Facility");
        var to = req.Status!.Value;
        if (to != ReadinessStatus.Ready && string.IsNullOrWhiteSpace(req.Note))
            throw AppException.BadRequest("Please describe why the facility is not fully ready.");

        var from = f.Readiness;
        f.Readiness = to;
        f.ReadinessNote = string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim();
        f.ReadinessUpdatedAt = Now;
        f.ReadinessUpdatedById = actor.Id;
        db.FacilityReadinessLogs.Add(new FacilityReadinessLog
        {
            FacilityId = f.Id, FromStatus = from, ToStatus = to, Note = f.ReadinessNote, ChangedById = actor.Id, ChangedAt = Now,
        });
        audit.Record(actor.Id, "facility.readiness", "Facility", f.Id, new { from, to, note = f.ReadinessNote });

        if (to == ReadinessStatus.NotReady && from != ReadinessStatus.NotReady)
        {
            var owners = await db.Bookings
                .Where(b => b.FacilityId == id && b.Status == BookingStatus.Approved && b.EndAt > Now && b.StartAt < Now.AddDays(14))
                .Select(b => b.RequesterId).Distinct().ToListAsync();
            notify.NotifyMany(owners, $"{f.Name} is Not Ready",
                $"Your upcoming booking may be affected: {f.ReadinessNote}", "#/bookings");
        }

        await db.SaveChangesAsync();
        return (await ListAsync(false)).First(x => x.Id == id);
    }

    // ---------- Assets ----------

    public Task<List<AssetDto>> ListAssetsAsync(int? facilityId, string? search)
    {
        var s = search?.Trim().ToLower() ?? "";
        return AssetQuery(a => (facilityId == null || a.FacilityId == facilityId) &&
                               (s == "" || a.Tag.ToLower().Contains(s) || a.Name.ToLower().Contains(s))).ToListAsync();
    }

    public async Task<AssetDetailDto> GetAssetAsync(int id)
    {
        var asset = await AssetQuery(a => a.Id == id).FirstOrDefaultAsync() ?? throw AppException.NotFound("Asset");
        var maintenance = await db.MaintenanceRecords.AsNoTracking().Where(m => m.AssetId == id)
            .OrderByDescending(m => m.PerformedAt).Take(50)
            .Select(m => new MaintenanceDto(m.Id, m.Description, m.TicketId, new PersonRef(m.PerformedBy.Id, m.PerformedBy.FullName), m.PerformedAt))
            .ToListAsync();
        var tickets = await db.Tickets.AsNoTracking().Where(t => t.AssetId == id)
            .OrderByDescending(t => t.CreatedAt).Take(50)
            .Select(t => new LinkedTicketDto(t.Id, t.Number, t.Title, t.Status.ToString(), t.Priority.ToString(), t.CreatedAt)).ToListAsync();
        var code = await db.QrCodes.Where(q => q.AssetId == id).Select(q => q.Code).FirstOrDefaultAsync();
        return new AssetDetailDto(asset, maintenance, tickets, code, maintenance.FirstOrDefault()?.Description);
    }

    public async Task<AssetDto> CreateAssetAsync(Actor actor, AssetRequest req)
    {
        RequireTechnical(actor);
        var tag = req.Tag.Trim().ToUpperInvariant();
        if (await db.Assets.AnyAsync(a => a.Tag == tag)) throw AppException.Conflict($"Asset tag {tag} already exists.");
        if (!await db.Facilities.AnyAsync(f => f.Id == req.FacilityId)) throw AppException.BadRequest("Facility does not exist.");
        var a = new Asset
        {
            Tag = tag, Name = req.Name.Trim(), Category = req.Category!.Value, SerialNumber = req.SerialNumber?.Trim(),
            FacilityId = req.FacilityId!.Value, CreatedAt = Now,
        };
        db.Assets.Add(a);
        await db.SaveChangesAsync();
        await qr.EnsureForAssetAsync(a.Id);
        audit.Record(actor.Id, "asset.create", "Asset", a.Id, new { a.Tag });
        await db.SaveChangesAsync();
        return (await GetAssetAsync(a.Id)).Asset;
    }

    public async Task<AssetDto> UpdateAssetReadinessAsync(Actor actor, int id, ReadinessRequest req)
    {
        RequireTechnical(actor);
        var a = await db.Assets.FindAsync(id) ?? throw AppException.NotFound("Asset");
        var from = a.Readiness;
        a.Readiness = req.Status!.Value;
        audit.Record(actor.Id, "asset.readiness", "Asset", a.Id, new { from, to = a.Readiness, note = req.Note });
        if (!string.IsNullOrWhiteSpace(req.Note))
        {
            db.MaintenanceRecords.Add(new MaintenanceRecord
            {
                AssetId = id, PerformedById = actor.Id, PerformedAt = Now, Description = $"Readiness {from} → {a.Readiness}: {req.Note.Trim()}",
            });
        }
        await db.SaveChangesAsync();
        return (await GetAssetAsync(id)).Asset;
    }

    public async Task<MaintenanceDto> AddMaintenanceAsync(Actor actor, int assetId, MaintenanceRequest req)
    {
        RequireTechnical(actor);
        if (!await db.Assets.AnyAsync(a => a.Id == assetId)) throw AppException.NotFound("Asset");
        var m = new MaintenanceRecord { AssetId = assetId, PerformedById = actor.Id, PerformedAt = Now, Description = req.Description.Trim() };
        db.MaintenanceRecords.Add(m);
        audit.Record(actor.Id, "asset.maintenance", "Asset", assetId);
        await db.SaveChangesAsync();
        var user = await db.Users.FindAsync(actor.Id);
        return new MaintenanceDto(m.Id, m.Description, null, new PersonRef(actor.Id, user!.FullName), m.PerformedAt);
    }

    // ---------- QR ----------

    public async Task<QrLookupDto> LookupQrAsync(Actor actor, string code)
    {
        var resolved = await qr.ResolveAsync(code, actor.Id);
        await db.SaveChangesAsync();
        if (resolved.EntityType == QrEntityType.Asset)
            return new QrLookupDto(resolved.Code, "Asset", await GetAssetAsync(resolved.AssetId!.Value), null);
        return new QrLookupDto(resolved.Code, "Facility", null, await GetAsync(resolved.FacilityId!.Value));
    }

    private IQueryable<AssetDto> AssetQuery(System.Linq.Expressions.Expression<Func<Asset, bool>> filter) =>
        db.Assets.AsNoTracking().Where(filter).OrderBy(a => a.Tag).Select(a => new AssetDto(
            a.Id, a.Tag, a.Name, a.Category.ToString(), a.SerialNumber,
            new PlaceRef(a.Facility.Id, a.Facility.Code, a.Facility.Name), a.Readiness.ToString(),
            db.Tickets.Count(t => t.AssetId == a.Id && t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed)));

    private static FacilityDto ToDto(LabFacility f, int assetCount, int openTickets) => new(
        f.Id, f.Code, f.Name, f.Building, f.Room, f.Type.ToString(), f.Capacity, f.IsBookable,
        f.Readiness.ToString(), f.ReadinessNote, f.ReadinessUpdatedAt, assetCount, openTickets);

    private static void RequireTechnical(Actor actor)
    {
        if (!actor.IsTechnical) throw AppException.Forbidden();
    }
}
