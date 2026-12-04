using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using KSEMatch.Application.Services.Implementation;
using KSEMatch.Application.Settings;
using KSEMatch.TestSupport;

namespace KSEMatch.Application.Tests;

public sealed class CommunityPostTests
{
    private readonly MemoryEventFlowStore store = new();
    private readonly DateTimeOffset now = DateTimeOffset.UtcNow;
    private readonly EventFlowSettings settings = new() { SlackWorkspaceUrl = "https://example-kse.slack.com" };
    private readonly UserAccount owner = new() { Id = Guid.NewGuid(), DisplayName = "Owner", SlackMemberId = "U012ABCDEF", IsPublished = true };
    private readonly FakeImages images = new();
    private CommunityPostService Service => new(store, store, images, settings, new FixedClock(now));
    private PostInput Input(int revision = 0) => new("A concert", "Looking for company", "", null, null, "", false, revision);
    public CommunityPostTests() { store.Users.Add(owner.Id, owner); }

    [Fact]
    public async Task SharingDoesNotEnrollCreatorOrAutomaticallyRequestFeedback()
    {
        var id = Guid.NewGuid();
        Assert.True((await Service.SaveAsync(owner.Id, id, Input(), null)).Success);
        var item = store.Events[id];
        Assert.Equal(owner.Id, item.CreatorId); Assert.True(item.IsPublished);
        Assert.Equal("Decide together", item.Location); Assert.Null(item.StartsAt);
        Assert.Equal(1, item.Revision); Assert.Empty(store.Interests);
        Assert.True((await Service.ActAsync(owner.Id, id, PostAction.Finish, 1)).Success);
        Assert.Empty(await new FeedbackService(store, new FixedClock(now)).PendingAsync(owner.Id));
        Assert.False(await store.IsFeedbackParticipantAsync(owner.Id, id));
        Assert.False((await Service.SaveAsync(owner.Id, id, Input(2), null)).Success);
    }

    [Theory]
    [InlineData("hidden")]
    [InlineData("disabled")]
    [InlineData("bad-slack")]
    [InlineData("missing")]
    public async Task PublicationRequiresReachableActiveProfile(string condition)
    {
        if (condition == "hidden") owner.IsPublished = false;
        if (condition == "disabled") owner.IsDisabled = true;
        if (condition == "bad-slack") owner.SlackMemberId = "bad";
        if (condition == "missing") store.Users.Clear();
        Assert.False((await Service.SaveAsync(owner.Id, Guid.NewGuid(), Input(), null)).Success);
        Assert.Empty(store.Events);
    }

    [Theory]
    [InlineData("short-title")]
    [InlineData("empty-description")]
    [InlineData("http-link")]
    [InlineData("credential-link")]
    [InlineData("past")]
    [InlineData("end-only")]
    [InlineData("reversed")]
    public async Task InvalidInputNeverProcessesImageOrSaves(string condition)
    {
        var input = Input();
        input = condition switch
        {
            "short-title" => input with { Title = "a" },
            "empty-description" => input with { Description = " " },
            "http-link" => input with { SourceUrl = "http://example.com" },
            "credential-link" => input with { SourceUrl = "https://password@example.com" },
            "past" => input with { StartsAt = now },
            "end-only" => input with { EndsAt = now.AddDays(1) },
            _ => input with { StartsAt = now.AddDays(2), EndsAt = now.AddDays(1) }
        };
        using var stream = new MemoryStream([1]);
        Assert.False((await Service.SaveAsync(owner.Id, Guid.NewGuid(), input, stream)).Success);
        Assert.Equal(0, images.Calls); Assert.Empty(store.Events);
    }

    [Fact]
    public async Task OtherOwnersAndCuratedEventsCannotBeChangedOrCancelled()
    {
        foreach (var creator in new Guid?[] { null, Guid.NewGuid() })
        {
            var id = Guid.NewGuid(); store.Events[id] = new() { Id = id, Title = "Protected", CreatorId = creator, IsPublished = true };
            using var image = new MemoryStream([1]);
            Assert.False((await Service.SaveAsync(owner.Id, id, Input(), image)).Success);
            Assert.False((await Service.ActAsync(owner.Id, id, PostAction.Cancel, 0)).Success);
            Assert.Equal("Protected", store.Events[id].Title); Assert.False(store.Events[id].IsCancelled);
        }
        Assert.Equal(0, images.Calls);
    }

    [Fact]
    public async Task PosterCanBeRetainedReplacedOrRemovedAndStaleEditsCannotOverwrite()
    {
        var id = Guid.NewGuid(); using var image = new MemoryStream([1]);
        Assert.True((await Service.SaveAsync(owner.Id, id, Input(), image)).Success);
        var firstPath = store.Events[id].ImagePath;
        Assert.Single(store.Posters);
        Assert.True((await Service.SaveAsync(owner.Id, id, Input(1), null)).Success);
        Assert.Equal(firstPath, store.Events[id].ImagePath);
        Assert.False((await Service.SaveAsync(owner.Id, id, Input(1) with { Title = "Stale overwrite" }, null)).Success);
        Assert.Equal("A concert", store.Events[id].Title);
        Assert.True((await Service.SaveAsync(owner.Id, id, Input(2), image)).Success);
        Assert.NotEqual(firstPath, store.Events[id].ImagePath);
        Assert.True((await Service.SaveAsync(owner.Id, id, Input(3) with { RemovePoster = true }, null)).Success);
        Assert.Empty(store.Posters); Assert.Empty(store.Events[id].ImagePath);
    }

    [Fact]
    public async Task InvalidPosterAndConflictingPosterChoicesLeaveExistingDataUntouched()
    {
        var id = Guid.NewGuid(); await Service.SaveAsync(owner.Id, id, Input(), null);
        using var image = new MemoryStream([1]); images.Reject = true;
        Assert.False((await Service.SaveAsync(owner.Id, id, Input(1), image)).Success);
        Assert.False((await Service.SaveAsync(owner.Id, id, Input(1) with { RemovePoster = true }, image)).Success);
        Assert.Equal(1, store.Events[id].Revision); Assert.Empty(store.Posters);
    }

    [Fact]
    public async Task FuturePlanCanBeCancelledButCannotBeFinishedEarly()
    {
        var id = Guid.NewGuid(); await Service.SaveAsync(owner.Id, id, Input() with { StartsAt = now.AddDays(1) }, null);
        Assert.False((await Service.ActAsync(owner.Id, id, PostAction.Finish, 1)).Success);
        Assert.True((await Service.ActAsync(owner.Id, id, PostAction.Cancel, 1)).Success);
        Assert.False((await Service.ActAsync(owner.Id, id, PostAction.Cancel, 1)).Success);
        Assert.Empty(await new FeedbackService(store, new FixedClock(now)).PendingAsync(owner.Id));
    }

    [Fact]
    public async Task CreatorIsContactableCanChooseInterestAndInterestHasNoCapacity()
    {
        var id = Guid.NewGuid(); await Service.SaveAsync(owner.Id, id, Input(), null);
        var flow = new EventFlowService(store, settings, new FixedClock(now));
        Assert.True((await flow.SetInterestAsync(owner.Id, id, true)).Success);
        Assert.True((await flow.SetInterestAsync(owner.Id, id, false)).Success);
        for (var i = 0; i < 50; i++)
        {
            var peer = new UserAccount { Id = Guid.NewGuid(), IsPublished = true, SlackMemberId = "U112ABCDEF" };
            store.Users.Add(peer.Id, peer);
            Assert.Equal(settings.ProfileUrl(owner.SlackMemberId), await flow.ContactAsync(peer.Id, id, owner.Id));
            Assert.True((await flow.SetInterestAsync(peer.Id, id, true)).Success);
        }
        Assert.Equal(50, (await store.InterestedPeopleAsync(id)).Count);
        owner.IsPublished = false;
        var actor = store.Users.Keys.Last();
        Assert.Null(await flow.ContactAsync(actor, id, owner.Id));
        Assert.Empty(await store.ListEventsAsync(actor, false, now));
    }

    [Fact]
    public async Task CreatorOptInIsRecordedOnceCanBeChangedAndEnablesFeedback()
    {
        var id = Guid.NewGuid();
        Assert.True((await Service.SaveAsync(owner.Id, id, Input() with { Interested = true }, null)).InterestChangedTo);
        Assert.True(await store.HasInterestAsync(owner.Id, id, true));
        Assert.Single(await store.InterestedPeopleAsync(id));
        Assert.Null((await Service.SaveAsync(owner.Id, id, Input(1) with { Interested = true }, null)).InterestChangedTo);
        Assert.Single(store.Usage, u => u.Action == "interest_joined");
        Assert.False((await Service.SaveAsync(owner.Id, id, Input(2) with { Interested = false }, null)).InterestChangedTo);
        Assert.False(await store.HasInterestAsync(owner.Id, id, true));
        Assert.True(await store.IsFeedbackParticipantAsync(owner.Id, id)); // Previous explicit participation, like other withdrawn users.
        Assert.True((await Service.ActAsync(owner.Id, id, PostAction.Finish, 3)).Success);
        Assert.Single(await new FeedbackService(store, new FixedClock(now)).PendingAsync(owner.Id));
    }

    [Fact]
    public async Task StalePostEditCannotChangeCreatorInterest()
    {
        var id = Guid.NewGuid();
        await Service.SaveAsync(owner.Id, id, Input() with { Interested = true }, null);
        Assert.False((await Service.SaveAsync(owner.Id, id, Input() with { Interested = false }, null)).Success);
        Assert.True(await store.HasInterestAsync(owner.Id, id, true));
    }

    private sealed class FixedClock(DateTimeOffset value) : TimeProvider { public override DateTimeOffset GetUtcNow() => value; }
    private sealed class FakeImages : IPosterProcessor
    {
        public int Calls; public bool Reject;
        public Task<PosterResult> ProcessAsync(Stream input, CancellationToken ct = default)
        { Calls++; return Task.FromResult(Reject ? new PosterResult(null, "Invalid image") : new PosterResult(new([1, 2], "image/webp", 10, 10))); }
    }
}
