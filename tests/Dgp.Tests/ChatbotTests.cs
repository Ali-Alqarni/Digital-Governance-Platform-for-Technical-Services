using System.Net;
using Dgp.Api.Domain;
using Dgp.Api.Services;

namespace Dgp.Tests;

public class ChatbotTests(DgpFactory factory) : IClassFixture<DgpFactory>
{
    [Fact]
    public async Task Resolved_chat_needs_no_ticket_and_credits_the_article()
    {
        var student = await factory.LoginAsync("student2");
        var s = await student.PostJson("/api/chatbot/sessions", new { category = "Network" });
        var id = s.Str("id");

        var reply = await student.PostJson($"/api/chatbot/sessions/{id}/messages", new { message = "wifi keeps disconnecting in the lab" });
        var article = reply.GetProperty("currentArticle");
        Assert.Contains("Wi-Fi", article.Str("title"));
        Assert.True(reply.GetProperty("awaitingFeedback").GetBoolean());
        Assert.False(reply.GetProperty("aiPowered").GetBoolean());

        var before = factory.WithDb(db => db.KnowledgeArticles.Single(a => a.Id == article.Int("id")).HelpfulCount);
        var done = await student.PostJson($"/api/chatbot/sessions/{id}/feedback", new { solved = true });
        Assert.Equal("Resolved", done.Str("outcome"));
        Assert.Equal(before + 1, factory.WithDb(db => db.KnowledgeArticles.Single(a => a.Id == article.Int("id")).HelpfulCount));

        await student.PostJson($"/api/chatbot/sessions/{id}/escalate", new { }, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Failed_fixes_escalate_into_a_prefilled_ticket_with_transcript()
    {
        var student = await factory.LoginAsync("student1");
        var tech = await factory.LoginAsync("tech1");

        var s = await student.PostJson("/api/chatbot/sessions", new { qrCode = "a-prj-110" });
        var id = s.Str("id");
        Assert.Equal("PRJ-110", s.GetProperty("asset").Str("tag"));

        var first = await student.PostJson($"/api/chatbot/sessions/{id}/messages", new { message = "The projector says no signal from my laptop HDMI" });
        var firstArticle = first.GetProperty("currentArticle").Int("id");
        var second = await student.PostJson($"/api/chatbot/sessions/{id}/feedback", new { solved = false });
        if (second.GetProperty("currentArticle").ValueKind != System.Text.Json.JsonValueKind.Null)
            Assert.NotEqual(firstArticle, second.GetProperty("currentArticle").Int("id")); // never repeats a tried fix

        var draft = await student.PostJson($"/api/chatbot/sessions/{id}/escalate", new { });
        Assert.Equal("Projector", draft.Str("category"));
        Assert.Contains("no signal", draft.Str("description"));
        Assert.Contains("Fixes already tried", draft.Str("description"));
        Assert.Equal(2, draft.Int("assetId"));

        var ticket = await student.PostJson("/api/tickets", new
        {
            title = draft.Str("title"), description = draft.Str("description"), category = draft.Str("category"), priority = draft.Str("priority"),
            assetId = draft.Int("assetId"), chatbotSessionId = id,
        }, HttpStatusCode.Created);
        var ticketId = ticket.GetProperty("summary").Int("id");

        var seenByTech = await tech.GetJson($"/api/tickets/{ticketId}");
        var transcript = seenByTech.GetProperty("chatTranscript").EnumerateArray().ToList();
        Assert.Contains(transcript, m => m.Str("sender") == "User" && m.Str("content").Contains("no signal"));

        var session = await student.GetJson($"/api/chatbot/sessions/{id}");
        Assert.Equal("Escalated", session.Str("outcome"));
        Assert.Equal(ticketId, session.Int("ticketId"));

        // One ticket per chat.
        await student.PostJson("/api/tickets", new { title = "Duplicate ticket", description = "Same chat again please", category = "Projector", priority = "Low", chatbotSessionId = id }, HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Sessions_are_private_to_their_owner()
    {
        var owner = await factory.LoginAsync("student1");
        var other = await factory.LoginAsync("student2");
        var id = (await owner.PostJson("/api/chatbot/sessions", new { })).Str("id");
        await other.PostJson($"/api/chatbot/sessions/{id}/messages", new { message = "hello" }, HttpStatusCode.NotFound);
        await other.GetJson($"/api/chatbot/sessions/{id}", HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Unknown_problem_offers_escalation_instead_of_inventing_a_fix()
    {
        var student = await factory.LoginAsync("student2");
        var id = (await student.PostJson("/api/chatbot/sessions", new { })).Str("id");
        var reply = await student.PostJson($"/api/chatbot/sessions/{id}/messages", new { message = "the door handle came off" });
        Assert.Equal(System.Text.Json.JsonValueKind.Null, reply.GetProperty("currentArticle").ValueKind);
        Assert.Contains("Create ticket", reply.GetProperty("messages").EnumerateArray().Last().Str("content"));
    }
}

public class UnitTests
{
    [Fact]
    public void Tokenizer_normalises_plurals_and_drops_stop_words()
    {
        var tokens = KnowledgeBaseService.Tokenize("The projectors keep disconnecting from my HDMI cables");
        Assert.Contains("projector", tokens);
        Assert.Contains("cable", tokens);
        Assert.Contains("hdmi", tokens);
        Assert.DoesNotContain("the", tokens);
        Assert.DoesNotContain("my", tokens);
    }

    [Fact]
    public void Tokenizer_keeps_arabic_words()
    {
        var tokens = KnowledgeBaseService.Tokenize("مشكلة في الانترنت");
        Assert.Contains("الانترنت", tokens);
        Assert.DoesNotContain("في", tokens);
    }

    [Theory]
    [InlineData("wifi is down", TicketCategory.Network)]
    [InlineData("the projector has no image", TicketCategory.Projector)]
    [InlineData("can't print my report", TicketCategory.Printer)]
    [InlineData("الطابعة لا تعمل", TicketCategory.Printer)]
    [InlineData("chair is broken", TicketCategory.Other)]
    public void Category_is_guessed_from_the_description(string text, TicketCategory expected) =>
        Assert.Equal(expected, ChatbotService.GuessCategory(text));

    [Fact]
    public void Sla_states_follow_the_priority_targets()
    {
        var policy = new SlaPolicy(Microsoft.Extensions.Options.Options.Create(new SlaOptions()));
        var created = new DateTime(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc);
        var t = new Ticket { Priority = TicketPriority.High, CreatedAt = created };
        policy.ApplyDueDates(t);

        Assert.Equal(created.AddHours(1), t.ResponseDueAt);
        Assert.Equal(created.AddHours(8), t.ResolutionDueAt);
        Assert.Equal(SlaState.OnTrack, policy.Evaluate(t, created.AddMinutes(10)));
        Assert.Equal(SlaState.Breached, policy.Evaluate(t, created.AddMinutes(90))); // no first response within 1 h
        t.FirstResponseAt = created.AddMinutes(20);
        Assert.Equal(SlaState.AtRisk, policy.Evaluate(t, created.AddHours(7)));
        t.ResolvedAt = created.AddHours(5);
        Assert.Equal(SlaState.Met, policy.Evaluate(t, created.AddHours(30)));
    }

    [Theory]
    [InlineData("a-prj-101", "a-prj-101")]
    [InlineData("  A-PRJ-101 ", "a-prj-101")]
    [InlineData("https://dgp.kau.edu.sa/#/qr/f-lab-101", "f-lab-101")]
    [InlineData("http://localhost:5080/#/qr/a-pc-101-01?x=1", "a-pc-101-01")]
    public void Qr_codes_are_normalised_from_label_urls(string raw, string expected) =>
        Assert.Equal(expected, QrService.NormalizeCode(raw));

    [Fact]
    public void Staff_transitions_never_skip_resolution()
    {
        Assert.DoesNotContain(TicketStatus.Closed, TicketService.StaffTransitions[TicketStatus.New]);
        Assert.DoesNotContain(TicketStatus.Closed, TicketService.StaffTransitions[TicketStatus.InProgress]);
        Assert.Empty(TicketService.StaffTransitions[TicketStatus.Closed]);
    }
}

public class ReportTests(DgpFactory factory) : IClassFixture<DgpFactory>
{
    [Fact]
    public async Task Dashboard_is_computed_from_seeded_records()
    {
        var tech = await factory.LoginAsync("tech1");
        var d = await tech.GetJson("/api/reports/dashboard");
        Assert.True(d.Int("ticketsCreated") >= 6);
        Assert.True(d.Int("openTickets") >= 3);
        Assert.Equal(4.5, d.GetProperty("avgRating").GetDouble());
        Assert.NotEmpty(d.GetProperty("workload").EnumerateArray());
        Assert.NotEmpty(d.GetProperty("byCategory").EnumerateArray());
    }

    [Fact]
    public async Task Knowledge_base_is_maintained_by_technical_staff_only()
    {
        var tech = await factory.LoginAsync("tech2");
        var student = await factory.LoginAsync("student1");
        var body = new { title = "Speakers not working in Hall A", symptomKeywords = "speaker, sound, audio, mic", steps = "Check the mute button\nRaise the volume on the wall panel", category = "Facility" };

        await student.PostJson("/api/kb", body, HttpStatusCode.Forbidden);
        var created = await tech.PostJson("/api/kb", body);
        Assert.Equal(2, created.GetProperty("steps").GetArrayLength());

        var updated = await tech.PutJson($"/api/kb/{created.Int("id")}", body);
        Assert.Equal(2, updated.Int("version"));

        var found = await student.GetJson("/api/kb?search=no%20sound%20from%20speakers");
        Assert.Contains(found.EnumerateArray(), a => a.Int("id") == created.Int("id"));

        await tech.PostJson($"/api/kb/{created.Int("id")}/retire", new { });
        var after = await student.GetJson("/api/kb?search=no%20sound%20from%20speakers");
        Assert.DoesNotContain(after.EnumerateArray(), a => a.Int("id") == created.Int("id"));
    }
}
