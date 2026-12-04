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
        (await Form(browser, "/profile", new() { ["DisplayName"] = "Poster", ["SlackMemberId"] = "U012ABCDEF", ["Publish"] = "true" })).StatusCode);

    [Fact]
    public async Task NewPostRoutesRequireSignInAndGuideUnpublishedUsersBackFromProfile()
    {
        var store = new MemoryEventFlowStore(); using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser();
        foreach (var path in new[] { "/events/new", "/events/mine", $"/events/{Guid.NewGuid()}/poster" })
            Assert.Equal(HttpStatusCode.Redirect, (await browser.GetAsync(path)).StatusCode);
        await LoginFlowTests.CompleteLogin(factory, browser);
        Assert.Contains("forPosting=True", (await browser.GetAsync("/events/new")).Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);
        var saved = await Form(browser, "/profile?forPosting=true", new()
        { ["DisplayName"] = "Poster", ["SlackMemberId"] = "U012ABCDEF", ["Publish"] = "true", ["ForPosting"] = "true" });
        Assert.Equal("/events/new", saved.Headers.Location!.OriginalString);
        var html = await browser.GetStringAsync("/events/new");
        Assert.Contains("multipart/form-data", html); Assert.Contains("data-poster-input", html);
    }

    [Fact]
    public async Task MultipartPosterIsOptimizedPrivateAndPreservedUntilRemoved()
    {
        var store = new MemoryEventFlowStore(); using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser); await Publish(browser);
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
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser); await Publish(browser);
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
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser); await Publish(browser);
        using var multipart = new MultipartFormDataContent(); var fields = Values(Guid.NewGuid());
        fields["__RequestVerificationToken"] = await LoginFlowTests.AntiforgeryToken(browser, "/events/new");
        foreach (var (key, value) in fields) multipart.Add(new StringContent(value), key);
        multipart.Add(new StringContent("<svg onload='alert(1)'></svg>"), "Poster", "poster.jpg");
        var result = await browser.PostAsync("/events/new", multipart);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Contains("could not be read", await result.Content.ReadAsStringAsync()); Assert.Empty(store.Events); Assert.Empty(store.Posters);
    }
}
