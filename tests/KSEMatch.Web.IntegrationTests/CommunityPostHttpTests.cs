using System.Net;
using KSEMatch.Application.Models;
using KSEMatch.Application.Analytics;
using KSEMatch.TestSupport;
using SkiaSharp;

namespace KSEMatch.Web.IntegrationTests;

public sealed class CommunityPostHttpTests
{
    private static async Task<HttpResponseMessage> Form(HttpClient browser, string page, Dictionary<string, string> values, string handler = "")
    {
        values["__RequestVerificationToken"] = await LoginFlowTests.AntiforgeryToken(browser, page);
        return await browser.PostAsync(page + handler, new FormUrlEncodedContent(values));
    }
    private static Dictionary<string, string> Values(Guid id, int revision = 0) => new()
    {
        ["PostId"] = id.ToString(), ["Revision"] = revision.ToString(), ["Title"] = "Anyone for a concert?",
        ["Description"] = "A plan outside campus", ["Location"] = "", ["SourceUrl"] = "", ["DecideTime"] = "true"
    };
    private static async Task Publish(HttpClient browser) => Assert.Equal(HttpStatusCode.Redirect,
        (await Form(browser, "/profile", new() { ["DisplayName"] = "Poster", ["Publish"] = "true" })).StatusCode);

    [Fact]
    public async Task NewPostRoutesRequireSignInAndGuideUnpublishedUsersBackFromProfile()
    {
        var store = new MemoryEventFlowStore(); using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser();
        foreach (var path in new[] { "/events/new", "/events/mine", $"/events/{Guid.NewGuid()}/poster" })
            Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync(path)).StatusCode);
        await LoginFlowTests.CompleteLogin(factory, browser);
        Assert.Contains("forPosting=True", (await browser.GetAsync("/events/new")).Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);
        Assert.Single(store.Users.Values).SlackMemberId = "U012ABCDEF";
        var saved = await Form(browser, "/profile?forPosting=true", new()
        { ["DisplayName"] = "Poster", ["Publish"] = "true", ["ForPosting"] = "true" });
        Assert.Equal("/events/new", saved.Headers.Location!.OriginalString);
        var html = await browser.GetStringAsync("/events/new");
        Assert.Contains("multipart/form-data", html); Assert.Contains("data-poster-input", html);
    }

    [Theory]
    [InlineData("18.30", "20:00", "StartTime", "start")]
    [InlineData("18:30", "8pm", "EndTime", "end")]
    public async Task InvalidEventTimesShowAnErrorByTheRelevantField(string start, string end, string field, string label)
    {
        var store = new MemoryEventFlowStore();
        using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, browser, savedSlack: "U012ABCDEF");
        await Publish(browser);
        var values = Values(Guid.NewGuid());
        var date = factory.Clock.GetUtcNow().AddDays(2).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        values["DecideTime"] = "false";
        values["StartDate"] = values["EndDate"] = date;
        values["StartTime"] = start;
        values["EndTime"] = end;

        var response = await Form(browser, "/events/new", values);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches($"""<span[^>]*data-valmsg-for="{field}"[^>]*>Enter the {label} time in 24-hour format, for example 18:30\.</span>""", html);
        Assert.Empty(store.Events);
    }

    [Fact]
    public async Task MultipartPosterIsOptimizedPrivateAndPreservedUntilRemoved()
    {
        var store = new MemoryEventFlowStore(); using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser, savedSlack: "U012ABCDEF"); await Publish(browser);
        var id = Guid.NewGuid(); var fields = Values(id);
        fields["CreatorId"] = Guid.NewGuid().ToString();
        fields["__RequestVerificationToken"] = await LoginFlowTests.AntiforgeryToken(browser, "/events/new");
        using var multipart = new MultipartFormDataContent();
        foreach (var (key, value) in fields) multipart.Add(new StringContent(value), key);
        using var bitmap = new SKBitmap(20, 30); using var image = SKImage.FromBitmap(bitmap);
        using var source = image.Encode(SKEncodedImageFormat.Png, 100);
        multipart.Add(new ByteArrayContent(source.ToArray()), "Poster", "untrusted-name.svg");
        var response = await browser.PostAsync("/events/new", multipart);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var item = store.Events[id]; var owner = Assert.Single(store.Users.Values);
        Assert.Equal(owner.Id, item.CreatorId); Assert.Null(item.StartsAt); Assert.Empty(store.Interests);
        var poster = await browser.GetAsync(item.ImagePath);
        Assert.Equal("image/webp", poster.Content.Headers.ContentType!.MediaType);
        Assert.True(poster.Headers.CacheControl!.NoStore);
        using (var anonymous = factory.Browser()) Assert.Equal(HttpStatusCode.Redirect, (await anonymous.GetAsync(item.ImagePath)).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Form(browser, $"/events/edit/{id}", Values(id, 1))).StatusCode);
        Assert.Single(store.Posters);
        var remove = Values(id, 2); remove["RemovePoster"] = "true";
        Assert.Equal(HttpStatusCode.Redirect, (await Form(browser, $"/events/edit/{id}", remove)).StatusCode);
        Assert.Empty(store.Posters);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/events/{id}/poster")).StatusCode);
    }

    [Fact]
    public async Task PostingWithoutPosterWorksAndOwnerSpoofAndCsrfCannotEditAnotherPost()
    {
        var store = new MemoryEventFlowStore(); using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser, savedSlack: "U012ABCDEF"); await Publish(browser);
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Redirect, (await Form(browser, "/events/new", Values(id))).StatusCode);
        var protectedId = Guid.NewGuid(); store.Events[protectedId] = new() { Id = protectedId, Title = "Curated", IsPublished = true };
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/events/edit/{protectedId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Form(browser, "/events/new", Values(protectedId))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync($"/events/edit/{id}", new FormUrlEncodedContent(Values(id, 1)))).StatusCode);
        Assert.Equal("Curated", store.Events[protectedId].Title);
        var item = store.Events[id];
        var details = await browser.GetStringAsync($"/events/{id}");
        Assert.Contains("You posted this plan", details); Assert.Contains(">I'm interested<", details);
        Assert.Equal(HttpStatusCode.Redirect, (await Form(browser, "/events/mine", new() { ["id"] = id.ToString(), ["revision"] = "1" }, "?handler=Finish")).StatusCode);
        Assert.DoesNotContain("How did it go?", await browser.GetStringAsync("/events"));
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/events/{id}/check-in")).StatusCode);
        Assert.True(item.OutcomeConfirmedEndedAt <= factory.Clock.GetUtcNow());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OwnerCanMarkStartOnlyPostFinishedEvenAfterFeedbackAutomaticallyOpens(bool previousDay)
    {
        var store = new MemoryEventFlowStore();
        using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, browser);
        Assert.Single(store.Users.Values).SlackMemberId = "U012ABCDEF";
        await Publish(browser);
        var now = factory.Clock.GetUtcNow();
        var today = CommunityTime.StartOfDayUtc(now);
        var actor = Assert.Single(store.Users.Values);
        var item = new CommunityEvent
        {
            Id = Guid.NewGuid(), Title = "Start-only meetup", CreatorId = actor.Id, IsPublished = true, Revision = 1,
            StartsAt = previousDay ? today.AddMinutes(-1) : today
        };
        store.Events[item.Id] = item;
        store.Interests[(actor.Id, item.Id)] = new() { UserId = actor.Id, EventId = item.Id, IsActive = true };
        var details = $"/events/{item.Id}";
        Assert.Equal(previousDay, (await browser.GetStringAsync(details)).Contains("Give or update feedback"));
        Assert.Contains(">Mark finished<", await browser.GetStringAsync("/events/mine"));

        var response = await Form(browser, "/events/mine", new() { ["id"] = item.Id.ToString(), ["revision"] = "1" }, "?handler=Finish");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(now, item.OutcomeConfirmedEndedAt);
        Assert.Null(item.EndsAt);
        Assert.DoesNotContain(">Mark finished<", await browser.GetStringAsync("/events/mine"));
        Assert.Contains("Give or update feedback", await browser.GetStringAsync(details));
    }

    [Fact]
    public async Task TourDismissalPersistsPerAccountAndRequiresCsrfButCanBeReopened()
    {
        var store = new MemoryEventFlowStore(); using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        Assert.Contains("tour-welcome", await browser.GetStringAsync("/events"));
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync("/events?handler=TourSeen", new FormUrlEncodedContent([]))).StatusCode);
        Assert.Equal(0, Assert.Single(store.Users.Values).TourVersion);
        await Form(browser, "/events", [], "?handler=TourSeen");
        Assert.Equal(1, Assert.Single(store.Users.Values).TourVersion);
        Assert.DoesNotContain("tour-welcome", await browser.GetStringAsync("/events"));
        Assert.Contains("data-auto-start=\"true\"", await browser.GetStringAsync("/events?tour=true"));
        Assert.Empty(store.Events); Assert.Empty(store.Interests);
        var script = await browser.GetAsync("/js/community.js"); Assert.Equal(HttpStatusCode.OK, script.StatusCode);
    }

    [Fact]
    public async Task ImageMarkupDisguisedAsJpegCannotBePublished()
    {
        var store = new MemoryEventFlowStore(); using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser, savedSlack: "U012ABCDEF"); await Publish(browser);
        using var multipart = new MultipartFormDataContent(); var fields = Values(Guid.NewGuid());
        fields["__RequestVerificationToken"] = await LoginFlowTests.AntiforgeryToken(browser, "/events/new");
        foreach (var (key, value) in fields) multipart.Add(new StringContent(value), key);
        multipart.Add(new StringContent("<svg onload='alert(1)'></svg>"), "Poster", "poster.jpg");
        var result = await browser.PostAsync("/events/new", multipart);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Contains("could not be read", await result.Content.ReadAsStringAsync()); Assert.Empty(store.Events); Assert.Empty(store.Posters);
    }
}
