using System.Security.Claims;
using System.Text;
using Dgp.Api.Data;
using Dgp.Api.Domain;
using Dgp.Api.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Dgp.Api.Services;

public class JwtOptions
{
    public string Issuer { get; set; } = "dgp";
    public string Audience { get; set; } = "dgp-clients";
    /// <summary>HMAC signing key, at least 32 characters. Must come from configuration/secrets, never source.</summary>
    public string Key { get; set; } = "";
    public int ExpiryHours { get; set; } = 8;

    public SymmetricSecurityKey SigningKey() => new(Encoding.UTF8.GetBytes(Key));
}

public record LoginResult(string Token, DateTime ExpiresAt, UserDto User);

public record UserDto(int Id, string Username, string FullName, string Email, string Role, string? Department)
{
    public static UserDto From(User u) => new(u.Id, u.Username, u.FullName, u.Email, u.Role.ToString(), u.Department);
}

public class AuthService(AppDbContext db, IOptions<JwtOptions> jwt, AuditService audit)
{
    private static readonly PasswordHasher<User> Hasher = new();

    public static string HashPassword(string password) => Hasher.HashPassword(null!, password);

    // هنا يوصل طلب الدخول في السيرفر: ندور على المستخدم ونتأكد من الباسورد
    public async Task<LoginResult> LoginAsync(string username, string password)
    {
        var normalized = username.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == normalized);

        // الباسورد ما يتخزن كنص عادي، يتخزن Hash. هنا نقارن الـ Hash، وإذا الحساب موقوف ما يدخل
        var verified = user is { IsActive: true } &&
                       Hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
        if (!verified)
        {
            audit.Record(user?.Id, "auth.login_failed", "User", user?.Id, new { username = normalized });
            await db.SaveChangesAsync();
            // Same message whether the user exists or not, to avoid account enumeration.
            throw new AppException(StatusCodes.Status401Unauthorized, "Invalid username or password.");
        }

        audit.Record(user!.Id, "auth.login", "User", user.Id);
        await db.SaveChangesAsync();

        // إذا الدخول صح، نسوي توكن JWT فيه رقم المستخدم ودوره (طالب / دكتور / فني) ووقت انتهاء
        var expires = DateTime.UtcNow.AddHours(jwt.Value.ExpiryHours);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Value.Issuer,
            Audience = jwt.Value.Audience,
            Expires = expires,
            SigningCredentials = new SigningCredentials(jwt.Value.SigningKey(), SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Role, user.Role.ToString()),
            ]),
        });

        return new LoginResult(token, expires, UserDto.From(user));
    }
}
