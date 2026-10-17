using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Dgp.Tests;

public class TicketTests(DgpFactory factory) : IClassFixture<DgpFactory>
{
    private static object NewTicket(string title = "Projector shows no signal", object? extra = null) => new
    {
        title,
        description = "HDMI cable connected but nothing on screen.",
        category = "Projector",
        priority = "High",
        facilityId = 1,
    };

    [Fact]
    public async Task Full_lifecycle_from_submission_to_rated_closure()
    {
        var student = await factory.LoginAsync("student1");
        var tech = await factory.LoginAsync("tech1");

        var created = await student.PostJson("/api/tickets", NewTicket(), HttpStatusCode.Created);
        var s = created.GetProperty("summary");
        var id = s.Int("id");
        Assert.Matches(@"^TCK-\d{4}-\d{5}$", s.Str("number"));
        Assert.StartsWith($"TCK-{DateTime.UtcNow:yyyy}", s.Str("number"));
        Assert.Equal("New", s.Str("status"));

        var techId = (await tech.GetJson("/api/auth/me")).Int("id");
        var assigned = await tech.PostJson($"/api/tickets/{id}/assign", new { assigneeId = techId });
        Assert.Equal("Assigned", assigned.GetProperty("summary").Str("status"));

        await tech.PostJson($"/api/tickets/{id}/status", new { status = "InProgress", note = "On my way" });

        // Governance rule: resolving needs a resolution summary.
        await tech.PostJson($"/api/tickets/{id}/status", new { status = "Resolved" }, HttpStatusCode.BadRequest);
        var resolved = await tech.PostJson($"/api/tickets/{id}/status", new { status = "Resolved", resolutionSummary = "Reseated HDMI and selected input HDMI 1." });
        Assert.Equal("Resolved", resolved.GetProperty("summary").Str("status"));
        Assert.Contains("Closed", resolved.GetProperty("allowedTransitions").EnumerateArray().Select(x => x.GetString()));

        var rated = await student.PostJson($"/api/tickets/{id}/feedback", new { rating = 5, comment = "Quick fix" });
        Assert.Equal("Closed", rated.GetProperty("summary").Str("status"));
        Assert.Equal(5, rated.GetProperty("feedback").Int("rating"));
        Assert.NotEqual(JsonValueKind.Null, rated.GetProperty("closedAt").ValueKind);
        Assert.NotEqual(JsonValueKind.Null, rated.GetProperty("firstResponseAt").ValueKind);

        var types = rated.GetProperty("updates").EnumerateArray().Select(u => u.Str("type")).ToList();
        Assert.Equal(["Created", "Assignment", "StatusChange", "StatusChange", "Feedback", "StatusChange"], types);

        await student.PostJson($"/api/tickets/{id}/feedback", new { rating = 4 }, HttpStatusCode.Conflict);

        var audit = factory.WithDb(db => db.AuditLogs.Where(a => a.EntityType == "Ticket" && a.EntityId == id.ToString()).Select(a => a.Action).ToList());
        Assert.Contains("ticket.create", audit);
        Assert.Contains("ticket.assign", audit);
        Assert.Contains("ticket.close", audit);

        var notified = factory.WithDb(db => db.Notifications.Count(n => n.Link == $"#/tickets/{id}"));
        Assert.True(notified >= 4);
    }

    [Theory]
    [InlineData("Closed")]
    [InlineData("Resolved")]
    public async Task Invalid_transitions_from_New_are_rejected(string target)
    {
        var student = await factory.LoginAsync("student2");
        var tech = await factory.LoginAsync("tech2");
        var id = (await student.PostJson("/api/tickets", NewTicket("Printer jam on second floor"), HttpStatusCode.Created)).GetProperty("summary").Int("id");
        await tech.PostJson($"/api/tickets/{id}/status", new { status = target, resolutionSummary = "Something long enough" }, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Requesters_only_see_their_own_tickets()
    {
        var owner = await factory.LoginAsync("student1");
        var other = await factory.LoginAsync("student2");
        var id = (await owner.PostJson("/api/tickets", NewTicket("Lab PC will not boot at seat 4"), HttpStatusCode.Created)).GetProperty("summary").Int("id");

        await other.GetJson($"/api/tickets/{id}", HttpStatusCode.NotFound);
        var list = await other.GetJson("/api/tickets?pageSize=100");
        Assert.DoesNotContain(list.GetProperty("items").EnumerateArray(), t => t.Int("id") == id);
    }

    [Fact]
    public async Task Required_fields_are_validated()
    {
        var student = await factory.LoginAsync("student1");
        await student.PostJson("/api/tickets", new { title = "Hi", description = "short", category = "Projector" }, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Technical_staff_cannot_submit_tickets()
    {
        var tech = await factory.LoginAsync("tech1");
        await tech.PostJson("/api/tickets", NewTicket(), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Reopen_returns_ticket_to_work_and_counts_it()
    {
        var student = await factory.LoginAsync("student1");
        var tech = await factory.LoginAsync("tech1");
        var id = (await student.PostJson("/api/tickets", NewTicket("Wi-Fi drops in LAB-101"), HttpStatusCode.Created)).GetProperty("summary").Int("id");
        await tech.PostJson($"/api/tickets/{id}/status", new { status = "InProgress" });
        await tech.PostJson($"/api/tickets/{id}/status", new { status = "Resolved", resolutionSummary = "Restarted the access point." });

        var reopened = await student.PostJson($"/api/tickets/{id}/reopen", new { reason = "Still dropping every few minutes" });
        Assert.Equal("InProgress", reopened.GetProperty("summary").Str("status"));
        Assert.Equal(1, reopened.Int("reopenCount"));
        Assert.Equal(JsonValueKind.Null, reopened.GetProperty("resolvedAt").ValueKind);
    }

    [Fact]
    public async Task Resolving_a_ticket_on_an_asset_adds_maintenance_history()
    {
        var student = await factory.LoginAsync("student1");
        var tech = await factory.LoginAsync("tech2");
        var id = (await student.PostJson("/api/tickets", new
        {
            title = "Printer PRN-201 not printing", description = "Jobs stuck in the queue.", category = "Printer", priority = "Low", assetId = 8,
        }, HttpStatusCode.Created)).GetProperty("summary").Int("id");
        await tech.PostJson($"/api/tickets/{id}/status", new { status = "InProgress" });
        await tech.PostJson($"/api/tickets/{id}/status", new { status = "Resolved", resolutionSummary = "Cleared the spooler and restarted printer." });

        var asset = await tech.GetJson("/api/assets/8");
        Assert.Contains(asset.GetProperty("maintenance").EnumerateArray(), m => m.Str("description").Contains("Cleared the spooler"));
    }

    [Fact]
    public async Task Attachments_are_validated_by_type_content_and_count()
    {
        var student = await factory.LoginAsync("student2");
        var id = (await student.PostJson("/api/tickets", NewTicket("Projector flickers in CLS-110"), HttpStatusCode.Created)).GetProperty("summary").Int("id");
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];

        MultipartFormDataContent Form(params (string Name, byte[] Data, string Type)[] files)
        {
            var form = new MultipartFormDataContent();
            foreach (var (name, data, type) in files)
            {
                var part = new ByteArrayContent(data);
                part.Headers.ContentType = new MediaTypeHeaderValue(type);
                form.Add(part, "files", name);
            }
            return form;
        }

        var ok = await HttpExtensions.Expect(await student.PostAsync($"/api/tickets/{id}/attachments", Form(("screen.png", png, "image/png"))), HttpStatusCode.OK);
        Assert.True(ok.GetProperty("attachments")[0].GetProperty("isImage").GetBoolean());

        // An executable renamed to .png is rejected by its content signature.
        await HttpExtensions.Expect(await student.PostAsync($"/api/tickets/{id}/attachments", Form(("evil.png", "MZ\x90\0"u8.ToArray(), "image/png"))), HttpStatusCode.BadRequest);
        await HttpExtensions.Expect(await student.PostAsync($"/api/tickets/{id}/attachments", Form(("run.exe", png, "application/octet-stream"))), HttpStatusCode.BadRequest);

        var four = Enumerable.Range(0, 4).Select(i => ($"p{i}.png", png, "image/png")).ToArray();
        await HttpExtensions.Expect(await student.PostAsync($"/api/tickets/{id}/attachments", Form(four)), HttpStatusCode.OK);
        await HttpExtensions.Expect(await student.PostAsync($"/api/tickets/{id}/attachments", Form(("sixth.png", png, "image/png"))), HttpStatusCode.BadRequest);

        var attachmentId = ok.GetProperty("attachments")[0].Int("id");
        var download = await student.GetAsync($"/api/tickets/{id}/attachments/{attachmentId}");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(png, await download.Content.ReadAsByteArrayAsync());

        var stranger = await factory.LoginAsync("student1");
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/tickets/{id}/attachments/{attachmentId}")).StatusCode);
    }

    [Fact]
    public async Task Ticket_submitted_from_a_QR_scan_gets_asset_and_location()
    {
        var student = await factory.LoginAsync("student1");
        var lookup = await student.GetJson("/api/qr/a-prj-101");
        Assert.Equal("Asset", lookup.Str("entityType"));

        var created = await student.PostJson("/api/tickets", new
        {
            title = "Projector lamp warning", description = "Lamp warning light is blinking red.", category = "Projector", priority = "Medium", qrCode = "http://localhost:5080/#/qr/a-prj-101",
        }, HttpStatusCode.Created);
        Assert.True(created.GetProperty("assetIdentifiedByQr").GetBoolean());
        Assert.Equal("PRJ-101", created.GetProperty("summary").GetProperty("asset").Str("tag"));
        Assert.Equal("LAB-101", created.GetProperty("summary").GetProperty("facility").Str("code"));

        var scans = factory.WithDb(db => db.QrScanLogs.Count(s => s.QrCode.Code == "a-prj-101"));
        Assert.Equal(1, scans); // lookup logs the scan; submitting the ticket does not double count it
        await student.GetJson("/api/qr/does-not-exist", HttpStatusCode.NotFound);
    }
}
