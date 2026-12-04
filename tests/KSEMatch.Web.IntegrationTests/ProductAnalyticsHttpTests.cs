using System.Collections.Concurrent;
using System.Net;
using KSEMatch.Application.Analytics;
using KSEMatch.Application.Models;
using KSEMatch.TestSupport;

namespace KSEMatch.Web.IntegrationTests;

public sealed class ProductAnalyticsHttpTests
{
    [Fact]
    public async Task OnlySuccessfulGetDiscoveryAndInitialSessionAreCaptured()
    {
        var store = new MemoryEventFlowStore();
        var item = new CommunityEvent { Id = Guid.NewGuid(), Title = "Analytics test", IsPublished = true };
        store.Events.Add(item.Id, item);
        var recorder = new Recorder();
        using var factory = new LoginWebFactory { EventStore = store, Analytics = recorder };
        using var browser = factory.Browser();
        await browser.GetAsync("/events"); // Anonymous redirect.
        Assert.Empty(recorder.Events);
        await LoginFlowTests.CompleteLogin(factory, browser);
        var actor = Assert.Single(store.Users.Values);
        Assert.Single(recorder.Events, e => e.Type == ProductEvent.LoginSucceeded);
        await browser.GetAsync("/account"); await browser.GetAsync("/healthz");
        await browser.GetAsync("/events"); await browser.GetAsync("/events?past=true");
        await browser.GetAsync("/events/" + item.Id);
        await browser.GetAsync("/events/" + Guid.NewGuid());
        await browser.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/events"));
        var token = await LoginFlowTests.AntiforgeryToken(browser, "/events/" + item.Id);
        var beforePost = recorder.Events.Count;
        // Invalid joining redisplays details with HTTP 200, and must not count as an open or join.
        var response = await browser.PostAsync($"/events/{item.Id}?handler=Interest", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["__RequestVerificationToken"] = token, ["interested"] = "true" }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(beforePost, recorder.Events.Count);
        Assert.Single(recorder.Events, e => e.Type == ProductEvent.LoginSucceeded);
        Assert.Equal(2, recorder.Events.Count(e => e.Type == ProductEvent.EventsOpened));
        Assert.Contains(recorder.Events, e => e.Type == ProductEvent.EventsOpened && e.Past == true);
        Assert.All(recorder.Events, e => Assert.Equal(actor.Id, e.ActorId));
        store.Unavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await browser.GetAsync("/events")).StatusCode);
        Assert.Equal(beforePost, recorder.Events.Count);
    }

    [Fact]
    public async Task DisabledTrackingCreatesNoSdkAndDeletionQueuesCleanupAfterAccountIsGone()
    {
        var store = new MemoryEventFlowStore();
        using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        Assert.Null(factory.Services.GetService(typeof(PostHog.IPostHogClient)));
        var actor = Assert.Single(store.Users.Values);
        var token = await LoginFlowTests.AntiforgeryToken(browser, "/profile");
        var deleted = await browser.PostAsync("/account?handler=Delete", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["confirmation"] = "DELETE", ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);
        Assert.Empty(store.Users);
        Assert.True(store.AnalyticsDeletionRequests.ContainsKey(actor.Id));
        Assert.Equal(factory.Clock.GetUtcNow(), store.AnalyticsDeletionRequests[actor.Id]);
    }

    [Fact]
    public async Task LoginAndPagesStillWorkWhenAnAnalyticsProviderThrows()
    {
        var store = new MemoryEventFlowStore();
        using var factory = new LoginWebFactory { EventStore = store, Analytics = new Recorder { Throw = true } };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/events")).StatusCode);
    }

    private sealed class Recorder : IProductAnalytics
    {
        public bool Throw { get; init; }
        public ConcurrentQueue<ProductAnalyticsEvent> Events { get; } = new();
        public void Capture(ProductAnalyticsEvent value)
        {
            if (Throw) throw new InvalidOperationException("Simulated analytics outage.");
            Events.Enqueue(value);
        }
    }
}
