using System.Security.Cryptography;
using Dgp.Api.Data;
using Dgp.Api.Domain;
using Dgp.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace Dgp.Api.Services;

public record QrResolution(string Code, QrEntityType EntityType, int? AssetId, int? FacilityId);

/// <summary>Physical-to-digital bridge (report 4.4.3): generate, resolve and log QR labels.</summary>
public class QrService(AppDbContext db, AuditService audit, IConfiguration config)
{
    public static string NewCode() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();

    /// <summary>URL encoded in the label; opening it in the app (or scanning in-app) resolves the code.</summary>
    public string LabelUrl(string code) => $"{(config["App:BaseUrl"] ?? "").TrimEnd('/')}/#/qr/{code}";

    public static byte[] RenderPng(string content)
    {
        using var data = QRCodeGenerator.GenerateQrCode(content, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(10);
    }

    public async Task<QrCode> EnsureForAssetAsync(int assetId)
    {
        var existing = await db.QrCodes.FirstOrDefaultAsync(q => q.AssetId == assetId);
        if (existing is not null) return existing;
        var qr = new QrCode { Code = NewCode(), EntityType = QrEntityType.Asset, AssetId = assetId };
        db.QrCodes.Add(qr);
        return qr;
    }

    public async Task<QrCode> EnsureForFacilityAsync(int facilityId)
    {
        var existing = await db.QrCodes.FirstOrDefaultAsync(q => q.FacilityId == facilityId);
        if (existing is not null) return existing;
        var qr = new QrCode { Code = NewCode(), EntityType = QrEntityType.Facility, FacilityId = facilityId };
        db.QrCodes.Add(qr);
        return qr;
    }

    /// <summary>Accepts either the bare code or a full label URL, so in-app scans of printed labels just work.</summary>
    // سواء الكود جا كرابط كامل أو كلمة بس (a-prj-101)، هنا ناخذ الكود من آخر الرابط
    // عشان كذا الملصق يشتغل حتى لو تغيّر رابط الموقع
    public static string NormalizeCode(string raw)
    {
        var value = raw.Trim();
        var marker = value.LastIndexOf("/qr/", StringComparison.OrdinalIgnoreCase);
        if (marker >= 0) value = value[(marker + 4)..];
        return value.Split('?', '#')[0].ToLowerInvariant();
    }

    /// <summary>Resolves a code and logs the scan (user, entity, timestamp) for audit and analytics.</summary>
    public async Task<QrResolution> ResolveAsync(string raw, int userId, bool logScan = true)
    {
        var code = NormalizeCode(raw);
        var qr = await db.QrCodes.Include(q => q.Asset).FirstOrDefaultAsync(q => q.Code == code)
                 ?? throw AppException.NotFound("QR code");

        // كل مسح يتسجل: مين مسح، أي جهاز، ومتى. هذا يفيد في التقارير والمراجعة
        if (logScan)
        {
            db.QrScanLogs.Add(new QrScanLog { QrCodeId = qr.Id, UserId = userId });
            audit.Record(userId, "qr.scan", qr.EntityType.ToString(), qr.AssetId ?? qr.FacilityId, new { code });
        }

        var facilityId = qr.EntityType == QrEntityType.Asset ? qr.Asset!.FacilityId : qr.FacilityId;
        return new QrResolution(qr.Code, qr.EntityType, qr.AssetId, facilityId);
    }
}
