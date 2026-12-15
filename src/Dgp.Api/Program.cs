using System.Globalization;
using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Dgp.Api.Data;
using Dgp.Api.Infrastructure;
using Dgp.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

// Identifiers such as TCK-2026-00001 and logs must not depend on the server's regional calendar (e.g. Hijri).
// هذا أول ملف يشتغل لما نشغّل السيرفر، كأنه "المفتاح الرئيسي" للنظام
// هنا نثبّت التاريخ على الميلادي عشان أرقام التذاكر ما تطلع بالهجري (هذا كان البق D-01)
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- Options ----------
builder.Services.Configure<JwtOptions>(config.GetSection("Jwt"));
builder.Services.Configure<SlaOptions>(config.GetSection("Sla"));
builder.Services.Configure<StorageOptions>(config.GetSection("Storage"));
builder.Services.Configure<AiOptions>(config.GetSection("Ai"));

var jwt = config.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key must be set to a secret of at least 32 characters (user secrets or the Jwt__Key environment variable).");

// ---------- Database: PostgreSQL by default, SQLite only as a no-install development fallback ----------
// هنا نربط النظام بقاعدة البيانات PostgreSQL عن طريق Entity Framework Core
var provider = config["Database:Provider"] ?? "PostgreSQL";
builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
        options.UseSqlite(config.GetConnectionString("Sqlite") ?? "Data Source=App_Data/dgp.db");
    else
        options.UseNpgsql(config.GetConnectionString("Postgres")
                          ?? throw new InvalidOperationException("ConnectionStrings:Postgres is not configured."));
});

// ---------- Application services ----------
// هنا نسجّل كل الخدمات (Services). كل خدمة مسؤولة عن جزء: التذاكر، الحجوزات، الـ QR، الشات بوت...
// الـ Controller ما يسوي منطق، بس يستقبل الطلب ويرسله للخدمة المناسبة
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddSingleton<SlaPolicy>();
builder.Services.AddSingleton<AttachmentStorage>();
builder.Services.AddScoped<QrService>();
builder.Services.AddScoped<TicketService>();
builder.Services.AddScoped<BookingService>();
builder.Services.AddScoped<FacilityService>();
builder.Services.AddScoped<KnowledgeBaseService>();
builder.Services.AddScoped<ChatbotService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddSingleton<ILlmClient>(sp =>
{
    var ai = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<AiOptions>>();
    var client = new AnthropicLlmClient(ai, sp.GetRequiredService<ILogger<AnthropicLlmClient>>());
    return client.IsAvailable ? client : new NullLlmClient();
});

// ---------- Authentication & authorization (FR1–FR3) ----------
// هنا إعداد تسجيل الدخول بالـ JWT: كل طلب لازم يجي معه توكن موقّع، والسيرفر يتأكد من التوقيع والصلاحية
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = jwt.SigningKey(),
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role,
        };
    });
builder.Services.AddAuthorization();

// هنا نحدد عدد المحاولات: 10 محاولات دخول بالدقيقة، عشان نمنع أحد يجرب باسوردات كثير (Brute force)
var loginPerMinute = config.GetValue("RateLimits:LoginPerMinute", 10);
var chatPerMinute = config.GetValue("RateLimits:ChatPerMinute", 20);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("login", http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = loginPerMinute, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("chat", http => RateLimitPartition.GetFixedWindowLimiter(
        http.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anon",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = chatPerMinute, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddExceptionHandler<AppExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

// ---------- Database initialisation ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsNpgsql()) await db.Database.MigrateAsync();
    else
    {
        Directory.CreateDirectory(Path.Combine(app.Environment.ContentRootPath, "App_Data"));
        await db.Database.EnsureCreatedAsync();
    }

    if (config.GetValue<bool>("Seed:Enabled"))
        await SeedData.RunAsync(db, scope.ServiceProvider.GetRequiredService<SlaPolicy>(), TimeProvider.System);
}

// ---------- HTTP pipeline ----------
app.UseExceptionHandler();
if (!app.Environment.IsDevelopment()) app.UseHsts();

// هنا نضيف Security Headers لكل رد من السيرفر: تمنع تضمين الموقع في موقع ثاني، وتمنع سكربتات من برا (CSP)
app.Use(async (http, next) =>
{
    var h = http.Response.Headers;
    h.XContentTypeOptions = "nosniff";
    h.XFrameOptions = "DENY";
    h["Referrer-Policy"] = "no-referrer";
    h["Permissions-Policy"] = "camera=(self), microphone=(), geolocation=()";
    h.ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; font-src 'self'; " +
        "img-src 'self' data: blob:; connect-src 'self'; media-src 'self' blob:; frame-ancestors 'none'; base-uri 'self'";
    await next();
});

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.MapControllers();
app.MapGet("/api/health", (ILlmClient llm) => Results.Ok(new { status = "ok", database = provider, ai = llm.IsAvailable }));

app.Run();

public partial class Program;
