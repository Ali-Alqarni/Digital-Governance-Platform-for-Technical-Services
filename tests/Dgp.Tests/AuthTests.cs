using System.Net;
using System.Net.Http.Json;

namespace Dgp.Tests;

public class AuthTests(DgpFactory factory) : IClassFixture<DgpFactory>
{
    [Fact]
    public async Task Login_with_valid_credentials_returns_token_and_role()
    {
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { username = "tech1", password = Dgp.Api.Data.SeedData.DemoPassword });
        var body = await HttpExtensions.Expect(res, HttpStatusCode.OK);
        Assert.False(string.IsNullOrEmpty(body.Str("token")));
        Assert.Equal("TechnicalStaff", body.GetProperty("user").Str("role"));
    }

    [Theory]
    [InlineData("tech1", "wrong-password")]
    [InlineData("nobody", "whatever")]
    public async Task Login_failures_share_one_generic_message(string username, string password)
    {
        var res = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { username, password });
        var body = await HttpExtensions.Expect(res, HttpStatusCode.Unauthorized);
        Assert.Equal("Invalid username or password.", body.Str("detail"));
    }

    [Fact]
    public async Task Api_requires_authentication()
    {
        var res = await factory.CreateClient().GetAsync("/api/tickets");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Theory]
    [InlineData("student1", "/api/reports/dashboard")]
    [InlineData("academic1", "/api/audit")]
    [InlineData("student1", "/api/users/technicians")]
    public async Task Role_based_access_blocks_non_technical_users(string username, string url)
    {
        var client = await factory.LoginAsync(username);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Students_cannot_request_bookings_or_decide_them()
    {
        var student = await factory.LoginAsync("student1");
        var start = DateTime.UtcNow.AddDays(3);
        await student.PostJson("/api/bookings", new { facilityId = 1, startAt = start, endAt = start.AddHours(1), purpose = "Study group" }, HttpStatusCode.Forbidden);
        await student.PostJson("/api/bookings/1/decision", new { approve = true, reason = "ok" }, HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Security_headers_are_sent()
    {
        var res = await factory.CreateClient().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("default-src 'self'", res.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("DENY", res.Headers.GetValues("X-Frame-Options").Single());
    }
}
