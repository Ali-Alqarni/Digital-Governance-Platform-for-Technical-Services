using System.Net;
using System.Text.Json;

namespace Dgp.Tests;

public class BookingTests(DgpFactory factory) : IClassFixture<DgpFactory>
{
    // Far enough ahead that seeded bookings never overlap.
    private static DateTime Slot(int dayOffset, int hourUtc) => DateTime.UtcNow.Date.AddDays(40 + dayOffset).AddHours(hourUtc);

    private static object Request(int facilityId, DateTime start, double hours, string? special = null) =>
        new { facilityId, startAt = start, endAt = start.AddHours(hours), purpose = "CPIS-499 lab", specialRequirements = special, attendees = 20 };

    [Fact]
    public async Task Overlapping_requests_are_blocked_once_a_booking_is_approved()
    {
        var rawan = await factory.LoginAsync("academic1");
        var khalid = await factory.LoginAsync("academic2");
        var tech = await factory.LoginAsync("tech1");

        var start = Slot(0, 6);
        var first = await rawan.PostJson("/api/bookings", Request(1, start, 2), HttpStatusCode.Created);
        Assert.Equal("Requested", first.Str("status"));
        Assert.Matches(@"^BKG-\d{4}-\d{5}$", first.Str("number"));

        await tech.PostJson($"/api/bookings/{first.Int("id")}/decision", new { approve = true, reason = "Lab free and ready" });

        // Overlaps the approved window [06:00, 08:00).
        var conflict = await khalid.PostJson("/api/bookings", Request(1, start.AddHours(1), 2), HttpStatusCode.Conflict);
        Assert.Contains("already booked", conflict.Str("detail"));
        // Touching intervals are fine: [08:00, 09:00).
        await khalid.PostJson("/api/bookings", Request(1, start.AddHours(2), 1), HttpStatusCode.Created);
        // Same time in another facility is fine.
        await khalid.PostJson("/api/bookings", Request(3, start, 2), HttpStatusCode.Created);

        Assert.True(factory.WithDb(db => db.AuditLogs.Any(a => a.Action == "booking.conflict")));
    }

    [Fact]
    public async Task Approving_requires_no_conflict_at_decision_time()
    {
        var a1 = await factory.LoginAsync("academic1");
        var a2 = await factory.LoginAsync("academic2");
        var tech = await factory.LoginAsync("tech2");
        var start = Slot(1, 6);

        // Both pending requests are allowed; only one can be approved.
        var b1 = await a1.PostJson("/api/bookings", Request(5, start, 2), HttpStatusCode.Created);
        var b2 = await a2.PostJson("/api/bookings", Request(5, start.AddHours(1), 2), HttpStatusCode.Created);
        await tech.PostJson($"/api/bookings/{b1.Int("id")}/decision", new { approve = true, reason = "First come" });
        await tech.PostJson($"/api/bookings/{b2.Int("id")}/decision", new { approve = true, reason = "Try" }, HttpStatusCode.Conflict);
        var rejected = await tech.PostJson($"/api/bookings/{b2.Int("id")}/decision", new { approve = false, reason = "Overlaps an approved session" });
        Assert.Equal("Rejected", rejected.Str("status"));
        Assert.Equal("Overlaps an approved session", rejected.Str("decisionReason"));
    }

    [Fact]
    public async Task Not_ready_facility_needs_explicit_override_and_owners_are_notified()
    {
        var academic = await factory.LoginAsync("academic1");
        var tech = await factory.LoginAsync("tech1");
        // Inside the 14-day warning window; CLS-110 has no seeded bookings.
        var start = DateTime.UtcNow.Date.AddDays(5).AddHours(6);

        var b = await academic.PostJson("/api/bookings", Request(4, start, 2), HttpStatusCode.Created);
        await tech.PostJson("/api/facilities/4/readiness", new { status = "NotReady" }, HttpStatusCode.BadRequest); // note required
        await tech.PostJson("/api/facilities/4/readiness", new { status = "NotReady", note = "Projector mount being repaired" });

        await tech.PostJson($"/api/bookings/{b.Int("id")}/decision", new { approve = true, reason = "Looks fine" }, HttpStatusCode.Conflict);
        var approved = await tech.PostJson($"/api/bookings/{b.Int("id")}/decision", new { approve = true, reason = "Repair finishes before the session", overrideReadiness = true });
        Assert.Equal("Approved", approved.Str("status"));

        // A second outage notifies the owner of the approved upcoming booking.
        await tech.PostJson("/api/facilities/4/readiness", new { status = "Ready" });
        await tech.PostJson("/api/facilities/4/readiness", new { status = "NotReady", note = "Water leak" });
        var notes = await academic.GetJson("/api/notifications");
        Assert.Contains(notes.GetProperty("items").EnumerateArray(), n => n.Str("title").Contains("Not Ready"));
        await tech.PostJson("/api/facilities/4/readiness", new { status = "Ready" });
    }

    [Fact]
    public async Task Special_requirements_open_a_linked_preparation_ticket()
    {
        var academic = await factory.LoginAsync("academic2");
        var tech = await factory.LoginAsync("tech2");
        var b = await academic.PostJson("/api/bookings", Request(5, Slot(3, 7), 3, "Install MATLAB on all PCs"), HttpStatusCode.Created);
        var approved = await tech.PostJson($"/api/bookings/{b.Int("id")}/decision", new { approve = true, reason = "Approved" });

        var ticketId = approved.GetProperty("preparationTicketId").GetInt32();
        var ticket = await tech.GetJson($"/api/tickets/{ticketId}");
        Assert.Equal(b.Int("id"), ticket.GetProperty("bookingId").GetInt32());
        Assert.Contains("MATLAB", ticket.Str("description"));
        Assert.Equal("Assigned", ticket.GetProperty("summary").Str("status"));
    }

    [Fact]
    public async Task Modifying_an_approved_booking_sends_it_back_for_approval_and_keeps_history()
    {
        var academic = await factory.LoginAsync("academic1");
        var tech = await factory.LoginAsync("tech1");
        var start = Slot(4, 6);
        var b = await academic.PostJson("/api/bookings", Request(3, start, 1), HttpStatusCode.Created);
        await tech.PostJson($"/api/bookings/{b.Int("id")}/decision", new { approve = true, reason = "Looks fine" });

        var modified = await academic.PutJson($"/api/bookings/{b.Int("id")}", Request(3, start.AddHours(2), 1));
        Assert.Equal("Requested", modified.Str("status"));
        Assert.Equal(JsonValueKind.Null, modified.GetProperty("decidedBy").ValueKind);

        var cancelled = await academic.PostJson($"/api/bookings/{b.Int("id")}/cancel", new { reason = "Class moved online" });
        Assert.Equal("Cancelled", cancelled.Str("status"));
        var actions = cancelled.GetProperty("history").EnumerateArray().Select(h => h.Str("action")).ToList();
        Assert.Equal(["Requested", "Approved", "Modified", "Cancelled"], actions);

        // Another academic cannot see or change it.
        var other = await factory.LoginAsync("academic2");
        await other.GetJson($"/api/bookings/{b.Int("id")}", HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Invalid_windows_are_rejected()
    {
        var academic = await factory.LoginAsync("academic1");
        var start = Slot(5, 6);
        await academic.PostJson("/api/bookings", new { facilityId = 1, startAt = start, endAt = start.AddHours(-1), purpose = "Backwards" }, HttpStatusCode.BadRequest);
        await academic.PostJson("/api/bookings", Request(1, DateTime.UtcNow.AddDays(-1), 1), HttpStatusCode.BadRequest);
        await academic.PostJson("/api/bookings", Request(1, start, 13), HttpStatusCode.BadRequest);
        await academic.PostJson("/api/bookings", Request(7, start, 1), HttpStatusCode.BadRequest); // server room is not bookable
    }

    [Fact]
    public async Task Calendar_hides_other_peoples_purpose_from_students()
    {
        var student = await factory.LoginAsync("student1");
        var from = DateTime.UtcNow.Date;
        var entries = await student.GetJson($"/api/bookings/calendar?from={from:O}&to={from.AddDays(30):O}");
        Assert.All(entries.EnumerateArray(), e => Assert.Equal(JsonValueKind.Null, e.GetProperty("purpose").ValueKind));
    }
}
