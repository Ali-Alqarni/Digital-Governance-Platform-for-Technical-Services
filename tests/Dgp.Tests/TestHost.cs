using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Dgp.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Dgp.Tests;

/// <summary>
/// Boots the real API in memory with its own SQLite file, seeded demo data and the AI layer off,
/// so every test class runs against an isolated, realistic database.
/// </summary>
public class DgpFactory : WebApplicationFactory<Program>
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dgp-tests", Guid.NewGuid().ToString("N"));

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_dir);
        builder.UseEnvironment("Testing");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:Sqlite", $"Data Source={Path.Combine(_dir, "test.db")}");
        builder.UseSetting("Jwt:Key", "test-signing-key-0123456789abcdefghijklmnop");
        builder.UseSetting("Seed:Enabled", "true");
        builder.UseSetting("Ai:Enabled", "false");
        builder.UseSetting("Storage:UploadsPath", Path.Combine(_dir, "uploads"));
        builder.UseSetting("RateLimits:LoginPerMinute", "1000");
        builder.UseSetting("RateLimits:ChatPerMinute", "1000");
    }

    public async Task<HttpClient> LoginAsync(string username)
    {
        var client = CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { username, password = SeedData.DemoPassword });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());
        return client;
    }

    public T WithDb<T>(Func<AppDbContext, T> f)
    {
        using var scope = Services.CreateScope();
        return f(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

public static class HttpExtensions
{
    public static async Task<JsonElement> PostJson(this HttpClient c, string url, object body, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var res = await c.PostAsJsonAsync(url, body, DgpFactory.Json);
        return await Expect(res, expected);
    }

    public static async Task<JsonElement> PutJson(this HttpClient c, string url, object body, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var res = await c.PutAsJsonAsync(url, body, DgpFactory.Json);
        return await Expect(res, expected);
    }

    public static async Task<JsonElement> GetJson(this HttpClient c, string url, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var res = await c.GetAsync(url);
        return await Expect(res, expected);
    }

    public static async Task<JsonElement> Expect(HttpResponseMessage res, HttpStatusCode expected)
    {
        var text = await res.Content.ReadAsStringAsync();
        Assert.True(res.StatusCode == expected, $"Expected {(int)expected} but got {(int)res.StatusCode}: {text}");
        return string.IsNullOrWhiteSpace(text) ? default : JsonDocument.Parse(text).RootElement.Clone();
    }

    public static string Str(this JsonElement e, string name) => e.GetProperty(name).GetString()!;
    public static int Int(this JsonElement e, string name) => e.GetProperty(name).GetInt32();
}
