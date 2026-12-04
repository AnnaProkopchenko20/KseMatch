using KSEMatch.Application.Analytics;
using KSEMatch.Application.Models;
using KSEMatch.Application.Services.Implementation;
using KSEMatch.Application.Settings;
using KSEMatch.TestSupport;

namespace KSEMatch.Application.Tests;

public sealed class ProductAnalyticsTests
{
    private readonly MemoryEventFlowStore store = new();
    private readonly Recorder analytics = new();
    private readonly EventFlowSettings settings = new() { SlackWorkspaceUrl = "https://example-kse.slack.com" };
    private readonly UserAccount actor = new() { Id = Guid.NewGuid(), DisplayName = "Private name", SlackMemberId = "U012ABCDEF", IsPublished = true };
    private readonly CommunityEvent item = new() { Id = Guid.NewGuid(), IsPublished = true, StartsAt = DateTimeOffset.UtcNow.AddDays(1) };

    public ProductAnalyticsTests()
    {
        store.Users.Add(actor.Id, actor); store.Events.Add(item.Id, item);
    }

    [Fact]
    public async Task InterestCapturesOnlyCommittedTransitionsAndReturnsUnchangedSuccess()
    {
        var flow = new AnalyticsEventFlowService(new EventFlowService(store, settings, TimeProvider.System), analytics, TimeProvider.System);
        actor.IsPublished = false;
        Assert.False((await flow.SetInterestAsync(actor.Id, item.Id, true)).Success);
        Assert.Empty(analytics.Events);
        actor.IsPublished = true;
        Assert.True((await flow.SetInterestAsync(actor.Id, item.Id, true)).Changed);
        var duplicate = await flow.SetInterestAsync(actor.Id, item.Id, true);
        Assert.True(duplicate.Success); Assert.False(duplicate.Changed);
        Assert.True((await flow.SetInterestAsync(actor.Id, item.Id, false)).Changed);
        Assert.False((await flow.SetInterestAsync(actor.Id, item.Id, false)).Changed);
        Assert.Equal(new[] { ProductEvent.InterestJoined, ProductEvent.InterestWithdrawn }, analytics.Events.Select(e => e.Type));
        Assert.Equal(2, store.Usage.Count);
    }

    [Fact]
    public async Task AnalyticsFailureCannotUndoSavedProfileOrInterestOrContact()
    {
        analytics.Throw = true;
        var profile = new AnalyticsProfileService(new ProfileService(store, settings, TimeProvider.System), analytics, TimeProvider.System);
        Assert.True((await profile.SaveAsync(actor.Id, new("Changed", "U012ABCDEF", true))).Success);
        Assert.Equal("Changed", actor.DisplayName);
        var flow = new AnalyticsEventFlowService(new EventFlowService(store, settings, TimeProvider.System), analytics, TimeProvider.System);
        Assert.True((await flow.SetInterestAsync(actor.Id, item.Id, true)).Changed);
        var other = new UserAccount { Id = Guid.NewGuid(), DisplayName = "Peer", SlackMemberId = "W012ABCDEF", IsPublished = true };
        store.Users.Add(other.Id, other);
        store.Interests.Add((other.Id, item.Id), new() { UserId = other.Id, EventId = item.Id, IsActive = true });
        Assert.Equal("https://example-kse.slack.com/team/W012ABCDEF", await flow.ContactAsync(actor.Id, item.Id, other.Id));
    }

    [Fact]
    public async Task InvalidAndEditedCheckInsKeepTheirDeclaredSubmissionSemantics()
    {
        store.Interests.Add((actor.Id, item.Id), new() { UserId = actor.Id, EventId = item.Id });
        var service = new AnalyticsCheckInService(new CheckInService(store, TimeProvider.System), analytics, TimeProvider.System);
        Assert.False((await service.SaveAsync(actor.Id, item.Id, new(null, null, null, null, null))).Success);
        Assert.Empty(analytics.Events);
        Assert.True((await service.SaveAsync(actor.Id, item.Id, new(false, null, null, null, null))).Success);
        Assert.True((await service.SaveAsync(actor.Id, item.Id, new(false, null, false, null, false))).Success);
        Assert.Single(store.CheckIns); Assert.Equal(2, analytics.Events.Count);
        Assert.Null(analytics.Events[0].Answers!.Agreed);
        Assert.Null(analytics.Events[1].Answers!.Agreed);
        Assert.All(analytics.Events, e => Assert.Equal(ProductEvent.CheckInSaved, e.Type));
    }

    [Fact]
    public async Task PostCheckboxCapturesOnlyCommittedInterestTransitions()
    {
        var service = new AnalyticsCommunityPostService(new CommunityPostService(store, store, new NoImages(), settings, TimeProvider.System), analytics, TimeProvider.System);
        var id = Guid.NewGuid();
        var input = new PostInput("Shared plan", "Company welcome", "", null, null, "", false, 0, true);
        Assert.True((await service.SaveAsync(actor.Id, id, input, null)).Success);
        Assert.True((await service.SaveAsync(actor.Id, id, input with { ExpectedRevision = 1 }, null)).Success);
        Assert.False((await service.SaveAsync(actor.Id, id, input with { Interested = false }, null)).Success);
        Assert.True((await service.SaveAsync(actor.Id, id, input with { ExpectedRevision = 2, Interested = false }, null)).Success);
        Assert.Equal(new[] { ProductEvent.PostPublished, ProductEvent.InterestJoined, ProductEvent.PostUpdated,
            ProductEvent.PostUpdated, ProductEvent.InterestWithdrawn }, analytics.Events.Select(e => e.Type));
        Assert.Equal(2, store.Usage.Count);
    }

    private sealed class NoImages : KSEMatch.Application.Services.IPosterProcessor
    {
        public Task<PosterResult> ProcessAsync(Stream input, CancellationToken ct = default) => throw new InvalidOperationException("No image expected.");
    }

    [Fact]
    public async Task DatabaseFailureDoesNotProduceAnAnalyticsSuccess()
    {
        store.Unavailable = true;
        var flow = new AnalyticsEventFlowService(new EventFlowService(store, settings, TimeProvider.System), analytics, TimeProvider.System);
        await Assert.ThrowsAnyAsync<Exception>(() => flow.SetInterestAsync(actor.Id, item.Id, true));
        Assert.Empty(analytics.Events);
    }

    private sealed class Recorder : IProductAnalytics
    {
        public bool Throw { get; set; }
        public List<ProductAnalyticsEvent> Events { get; } = [];
        public void Capture(ProductAnalyticsEvent value)
        {
            if (Throw) throw new InvalidOperationException("Simulated provider outage.");
            Events.Add(value);
        }
    }
}
