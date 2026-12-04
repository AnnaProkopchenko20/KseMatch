using System.Net;
using System.Text.RegularExpressions;
using KSEMatch.Application.Analytics;
using KSEMatch.Application.Models;
using KSEMatch.TestSupport;

namespace KSEMatch.Web.IntegrationTests;

public sealed class FeedbackHttpTests
{
    private static CommunityEvent EndedEvent(string title = "Finished event") => new()
    {
        Id = Guid.NewGuid(), Title = title, IsPublished = true,
        StartsAt = DateTimeOffset.UtcNow.AddHours(-3), EndsAt = DateTimeOffset.UtcNow.AddHours(-1)
    };
    private static string Hidden(string html, string name) => WebUtility.HtmlDecode(
        Regex.Match(html, "name=\"" + name + "\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
    private static Dictionary<string, string> FinalValues(string html) => new()
    {
        ["__RequestVerificationToken"] = LoginFlowTests.ReadRequestToken(html), ["FinalFeedback"] = "true",
        ["RequestId"] = Hidden(html, "RequestId"), ["Revision"] = Hidden(html, "Revision"),
        ["Contacted"] = "false", ["Outcome"] = "1", ["HelpfulnessRating"] = "1"
    };

    [Fact]
    public async Task ContactOnlyFeedbackSupportsRetriesEditsAndPrivateComments()
    {
        var store = new MemoryEventFlowStore(); var item = EndedEvent(); store.Events.Add(item.Id, item);
        var analytics = new Recorder();
        using var factory = new LoginWebFactory { EventStore = store, Analytics = analytics };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        var actor = Assert.Single(store.Users.Values);
        await store.RecordUsageAsync(actor.Id, item.Id, "contact_attempt", factory.Clock.GetUtcNow());
        Assert.Contains("Give feedback", await browser.GetStringAsync("/events"));
        var path = $"/events/{item.Id}/check-in";
        var html = await browser.GetStringAsync(path);
        Assert.Contains("What happened on the day?", html); Assert.Contains("How helpful was KSEMatch", html);
        var values = FinalValues(html); values["ImprovementComment"] = "<script>private feedback</script>";
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync(path, new FormUrlEncodedContent(values))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync(path, new FormUrlEncodedContent(values))).StatusCode);
        var saved = Assert.Single(store.CheckIns).Value;
        Assert.Equal(1, saved.FeedbackRevision); Assert.Equal("<script>private feedback</script>", saved.ImprovementComment);
        Assert.Single(analytics.Events, e => e.Type == ProductEvent.FeedbackSubmitted);
        Assert.DoesNotContain("Give feedback", await browser.GetStringAsync("/events"));
        html = await browser.GetStringAsync(path);
        Assert.Contains("&lt;script&gt;private feedback&lt;/script&gt;", html);
        Assert.Contains("Update feedback", html);
        var edit = FinalValues(html); edit["Outcome"] = "2";
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync(path, new FormUrlEncodedContent(edit))).StatusCode);
        Assert.Equal(2, store.CheckIns[(actor.Id, item.Id)].FeedbackRevision);
        Assert.Equal(AttendanceOutcome.AttendedAlone, store.CheckIns[(actor.Id, item.Id)].AttendanceOutcome);
        var stale = await browser.PostAsync(path, new FormUrlEncodedContent(values));
        Assert.Contains("changed in another tab", await stale.Content.ReadAsStringAsync());
        Assert.Equal(2, store.CheckIns[(actor.Id, item.Id)].FeedbackRevision);
        Assert.Equal(2, analytics.Events.Count(e => e.Type == ProductEvent.FeedbackSubmitted));
    }

    [Fact]
    public async Task PromptSnoozeDismissalAndSeeAllArePersistentAndRequireAntiforgery()
    {
        var store = new MemoryEventFlowStore();
        foreach (var title in new[] { "First", "Second", "Third", "Fourth" }) { var e = EndedEvent(title); store.Events.Add(e.Id, e); }
        using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser, remember: true);
        var actor = Assert.Single(store.Users.Values);
        foreach (var item in store.Events.Values) store.Interests[(actor.Id, item.Id)] = new() { UserId = actor.Id, EventId = item.Id };
        var html = await browser.GetStringAsync("/events");
        Assert.Equal(3, Regex.Matches(html, "class=\"feedback-prompt\"").Count);
        Assert.Contains("See all 4 pending feedback forms", html);
        Assert.Equal(4, Regex.Matches(await browser.GetStringAsync("/events?allFeedback=true"), "class=\"feedback-prompt\"").Count);
        var eventId = store.Events.Keys.First();
        var values = new Dictionary<string, string> { ["eventId"] = eventId.ToString() };
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync("/events?handler=Snooze", new FormUrlEncodedContent(values))).StatusCode);
        values["__RequestVerificationToken"] = LoginFlowTests.ReadRequestToken(html);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync("/events?handler=Snooze", new FormUrlEncodedContent(values))).StatusCode);
        Assert.Equal(factory.Clock.GetUtcNow().AddHours(24), store.FeedbackPrompts[(actor.Id, eventId)].SnoozedUntil);
        factory.Clock.Advance(TimeSpan.FromHours(24));
        Assert.Contains("See all 4 pending feedback forms", await browser.GetStringAsync("/events"));
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync("/events?handler=Dismiss", new FormUrlEncodedContent(values))).StatusCode);
        factory.Clock.Advance(TimeSpan.FromHours(24));
        Assert.DoesNotContain("See all 4", await browser.GetStringAsync("/events"));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync($"/events/{eventId}/check-in")).StatusCode);
    }

    [Fact]
    public async Task DueFeedbackIsProminentWithOptionalNudgeAndAnExplicitTourPreview()
    {
        var store = new MemoryEventFlowStore(); var item = EndedEvent(); store.Events[item.Id] = item;
        using var factory = new LoginWebFactory { EventStore = store }; using var browser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, browser); var actor = Assert.Single(store.Users.Values);
        var html = await browser.GetStringAsync("/events");
        Assert.DoesNotContain("id=\"feedback-nudge\"", html);
        Assert.Contains("data-tour-feedback-preview", html); // The preview exists even before participation.
        store.Interests[(actor.Id, item.Id)] = new() { UserId = actor.Id, EventId = item.Id };
        html = await browser.GetStringAsync("/events");
        Assert.Contains("id=\"feedback-nudge\"", html);
        Assert.Contains("data-auto-start=\"true\"", Regex.Match(html, "<dialog class=\"feedback-nudge\"[^>]*>").Value);
        Assert.True(html.IndexOf("id=\"feedback-reminders\"", StringComparison.Ordinal) < html.IndexOf("<nav class=\"flow-tabs\"", StringComparison.Ordinal));
        Assert.Contains("1 awaiting feedback", html);
        Assert.Empty(store.CheckIns); Assert.Empty(store.FeedbackPrompts);
        var tour = await browser.GetStringAsync("/events?tour=true");
        Assert.Contains("data-auto-start=\"false\"", Regex.Match(tour, "<dialog class=\"feedback-nudge\"[^>]*>").Value);
        var details = await browser.GetStringAsync($"/events/{item.Id}");
        Assert.Contains("class=\"event-feedback-callout\"", details);
        Assert.Contains("Give or update feedback", details);
        Assert.True(details.IndexOf("class=\"event-feedback-callout\"", StringComparison.Ordinal) < details.IndexOf("class=\"event-facts\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task FinalFeedbackRejectsEarlyEventsAndOutsiders()
    {
        var store = new MemoryEventFlowStore(); var item = EndedEvent(); item.EndsAt = null;
        store.Events.Add(item.Id, item);
        using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        item.StartsAt = CommunityTime.StartOfDayUtc(factory.Clock.GetUtcNow());
        var actor = Assert.Single(store.Users.Values); var path = $"/events/{item.Id}/check-in";
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(path)).StatusCode);
        store.Interests[(actor.Id, item.Id)] = new() { UserId = actor.Id, EventId = item.Id };
        var html = await browser.GetStringAsync(path);
        Assert.Contains("Update your plans", html); Assert.DoesNotContain("name=\"Outcome\"", html);
        var values = FinalValues(html);
        Assert.Contains("Feedback opens after", await (await browser.PostAsync(path, new FormUrlEncodedContent(values))).Content.ReadAsStringAsync());
        Assert.Empty(store.CheckIns);
        item.OutcomeConfirmedEndedAt = factory.Clock.GetUtcNow();
        html = await browser.GetStringAsync(path); values = FinalValues(html);
        values["Outcome"] = "3";
        Assert.Contains("requires contact", await (await browser.PostAsync(path, new FormUrlEncodedContent(values))).Content.ReadAsStringAsync());
        Assert.Empty(store.CheckIns);
    }

    [Fact]
    public async Task StartOnlyCuratedEventGetsPromptAndFinalFormAfterKyivMidnight()
    {
        var store = new MemoryEventFlowStore(); var item = EndedEvent(); item.EndsAt = null;
        using var factory = new LoginWebFactory { EventStore = store };
        item.StartsAt = CommunityTime.StartOfDayUtc(factory.Clock.GetUtcNow()).AddMinutes(-1);
        store.Events[item.Id] = item;
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        var actor = Assert.Single(store.Users.Values);
        store.Interests[(actor.Id, item.Id)] = new() { UserId = actor.Id, EventId = item.Id, IsActive = false };
        Assert.Contains("1 awaiting feedback", await browser.GetStringAsync("/events"));
        Assert.Contains("Give or update feedback", await browser.GetStringAsync($"/events/{item.Id}"));
        var path = $"/events/{item.Id}/check-in";
        var html = await browser.GetStringAsync(path);
        Assert.Contains("feedback opened after the start date ended in Kyiv", html);
        Assert.Contains("What happened on the day?", html);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync(path, new FormUrlEncodedContent(FinalValues(html)))).StatusCode);
        Assert.Equal(AttendanceOutcome.DidNotAttend, store.CheckIns[(actor.Id, item.Id)].AttendanceOutcome);
        Assert.DoesNotContain("1 awaiting feedback", await browser.GetStringAsync("/events"));
        Assert.Null(item.EndsAt); Assert.Null(item.OutcomeConfirmedEndedAt);
    }

    private sealed class Recorder : IProductAnalytics
    {
        public List<ProductAnalyticsEvent> Events { get; } = [];
        public void Capture(ProductAnalyticsEvent value) => Events.Add(value);
    }
}
