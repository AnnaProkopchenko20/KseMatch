using KSEMatch.Application.Models;
using KSEMatch.Application.Services.Implementation;
using KSEMatch.Application.Settings;
using KSEMatch.TestSupport;

namespace KSEMatch.Application.Tests;

public sealed class EventFlowServiceTests
{
    private readonly MemoryEventFlowStore store = new();
    private readonly EventFlowSettings settings = new() { SlackWorkspaceUrl = "https://example-kse.slack.com" };
    private readonly DateTimeOffset now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
    private readonly UserAccount user;
    private readonly CommunityEvent item;
    public EventFlowServiceTests()
    {
        user = new() { Id = Guid.NewGuid(), GoogleSubject = "subject", DisplayName = "Student", SlackMemberId = "U012ABCDEF", IsPublished = true, CreatedAt = now.AddDays(-1), FirstLookingAt = now.AddDays(-1) };
        item = new() { Id = Guid.NewGuid(), Title = "Test event", StartsAt = now.AddDays(1), EndsAt = now.AddDays(1).AddHours(2), IsPublished = true };
        store.Users.Add(user.Id, user); store.Events.Add(item.Id, item);
    }
    private TimeProvider Clock => new FixedClock(now);

    [Theory]
    [InlineData("", "U012ABCDEF")]
    [InlineData("Good name", "https://attacker.com")]
    [InlineData("Bad\nname", "U012ABCDEF")]
    [InlineData("Good name", "U012ABCDEF/redirect")]
    public async Task InvalidProfileIsNotSaved(string name, string member)
    {
        var result = await new ProfileService(store, settings, Clock).SaveAsync(user.Id, new(name, member, true));
        Assert.False(result.Success); Assert.Equal("Student", user.DisplayName);
    }

    [Fact]
    public async Task ProfileNormalisesInputAndCanWithdrawVisibility()
    {
        store.Interests[(user.Id, item.Id)] = new() { UserId = user.Id, EventId = item.Id, IsActive = true };
        var result = await new ProfileService(store, settings, Clock).SaveAsync(user.Id, new("  New name  ", " U012ABCDEF ", false));
        Assert.True(result.Success); Assert.Equal("New name", user.DisplayName); Assert.False(user.IsPublished);
        Assert.Empty(await store.InterestedPeopleAsync(item.Id));
    }

    [Theory]
    [InlineData("https://attacker.com")]
    [InlineData("https://example.slack.com.attacker.com")]
    [InlineData("https://app.slack.com/client/T123")]
    [InlineData("http://example.slack.com")]
    [InlineData("https://user:password@example.slack.com")]
    public void SlackConfigurationCannotBecomeAnArbitraryRedirect(string url)
    { settings.SlackWorkspaceUrl = url; Assert.Null(settings.ProfileUrl("U012ABCDEF")); }

    [Fact]
    public void NativeSlackLinkRequiresWorkspaceAndMemberIds()
    {
        Assert.Null(settings.AppContactUrl("U012ABCDEF"));
        settings.SlackWorkspaceId = "T012ABCDEF";
        Assert.Equal("slack://user?team=T012ABCDEF&id=U012ABCDEF", settings.AppContactUrl("U012ABCDEF"));
        Assert.Null(settings.AppContactUrl("U012ABCDEF&team=OTHER"));
        settings.SlackWorkspaceId = "T012ABCDEF&redirect=other";
        Assert.Null(settings.AppContactUrl("U012ABCDEF"));
        settings.SlackWorkspaceId = "kse_students";
        Assert.Null(settings.AppContactUrl("U012ABCDEF"));
    }

    [Fact]
    public async Task HidingAnExistingProfileDoesNotDependOnSlackConfiguration()
    {
        settings.SlackWorkspaceUrl = "";
        store.Interests[(user.Id, item.Id)] = new() { UserId = user.Id, EventId = item.Id, IsActive = true };
        Assert.True((await new ProfileService(store, settings, Clock).SaveAsync(user.Id, new("Student", "U012ABCDEF", false))).Success);
        Assert.False(user.IsPublished);
        Assert.False(store.Interests[(user.Id, item.Id)].IsActive);
    }

    [Fact]
    public async Task DuplicateInterestDoesNotInflateCounts()
    {
        var service = new EventFlowService(store, settings, Clock);
        Assert.True((await service.SetInterestAsync(user.Id, item.Id, true)).Success);
        Assert.True((await service.SetInterestAsync(user.Id, item.Id, true)).Success);
        Assert.Single(store.Interests); Assert.Single(store.Usage);
        Assert.True((await service.SetInterestAsync(user.Id, item.Id, false)).Success);
        Assert.Empty(await store.InterestedPeopleAsync(item.Id));
    }

    [Theory]
    [InlineData("unpublished-profile")]
    [InlineData("disabled-user")]
    [InlineData("cancelled")]
    [InlineData("started")]
    [InlineData("draft-event")]
    [InlineData("ended-without-start")]
    [InlineData("confirmed-ended")]
    public async Task JoiningRequiresEligibleUserAndUpcomingPublishedEvent(string condition)
    {
        switch (condition)
        {
            case "unpublished-profile": user.IsPublished = false; break;
            case "disabled-user": user.IsDisabled = true; break;
            case "cancelled": item.IsCancelled = true; break;
            case "started": item.StartsAt = now; break;
            case "draft-event": item.IsPublished = false; break;
            case "ended-without-start": item.StartsAt = null; item.EndsAt = now; break;
            case "confirmed-ended": item.OutcomeConfirmedEndedAt = now; break;
        }
        Assert.False((await new EventFlowService(store, settings, Clock).SetInterestAsync(user.Id, item.Id, true)).Success);
        Assert.Empty(store.Interests); Assert.Empty(store.Usage);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task InterestAndContactWorkWithIncompleteSchedule(bool missingStart, bool missingEnd)
    {
        if (missingStart) item.StartsAt = null;
        if (missingEnd) item.EndsAt = null;
        var service = new EventFlowService(store, settings, Clock);
        Assert.True((await service.SetInterestAsync(user.Id, item.Id, true)).Success);
        var peer = new UserAccount { Id = Guid.NewGuid(), DisplayName = "Peer", SlackMemberId = "W012ABCDEF", IsPublished = true };
        store.Users.Add(peer.Id, peer);
        store.Interests[(peer.Id, item.Id)] = new() { UserId = peer.Id, EventId = item.Id, IsActive = true };
        Assert.Equal("https://example-kse.slack.com/team/W012ABCDEF", await service.ContactAsync(user.Id, item.Id, peer.Id));
        Assert.Single(store.Usage, x => x.Action == "interest_joined");
        Assert.Single(store.Usage, x => x.Action == "contact_attempt");
    }

    [Fact]
    public async Task WithdrawRemainsPossibleAfterCancellation()
    {
        store.Interests[(user.Id, item.Id)] = new() { UserId = user.Id, EventId = item.Id, IsActive = true };
        item.IsCancelled = true; user.IsPublished = false;
        Assert.True((await new EventFlowService(store, settings, Clock).SetInterestAsync(user.Id, item.Id, false)).Success);
        Assert.False(store.Interests[(user.Id, item.Id)].IsActive);
    }

    [Fact]
    public async Task ContactRequiresAnActivePublishedPeerAndRecordsOnlyAnAttempt()
    {
        var peer = new UserAccount { Id = Guid.NewGuid(), DisplayName = "Peer", SlackMemberId = "W012ABCDEF", IsPublished = true };
        store.Users.Add(peer.Id, peer);
        var service = new EventFlowService(store, settings, Clock);
        Assert.Null(await service.ContactAsync(user.Id, item.Id, peer.Id));
        store.Interests[(peer.Id, item.Id)] = new() { UserId = peer.Id, EventId = item.Id, IsActive = true };
        Assert.Equal("https://example-kse.slack.com/team/W012ABCDEF", await service.ContactAsync(user.Id, item.Id, peer.Id));
        Assert.Equal("contact_attempt", Assert.Single(store.Usage).Action); Assert.Empty(store.CheckIns);
        peer.IsPublished = false; Assert.Null(await service.ContactAsync(user.Id, item.Id, peer.Id));
    }

    [Fact]
    public async Task CheckInKeepsUnknownOutcomesAndCanReportCancellationAfterAgreement()
    {
        store.Interests[(user.Id, item.Id)] = new() { UserId = user.Id, EventId = item.Id, IsActive = false };
        var service = new CheckInService(store, Clock);
        Assert.True((await service.SaveAsync(user.Id, item.Id, new(true, DateOnly.FromDateTime(now.DateTime), true, null, true))).Success);
        Assert.Null(store.CheckIns[(user.Id, item.Id)].AttendedTogether);
        item.EndsAt = now.AddHours(-1);
        Assert.True((await service.SaveAsync(user.Id, item.Id, new(true, DateOnly.FromDateTime(now.DateTime), true, false, true))).Success);
        Assert.False(store.CheckIns[(user.Id, item.Id)].AttendedTogether);
        Assert.Single(store.CheckIns);
    }

    [Theory]
    [InlineData("no-interest")]
    [InlineData("missing-answer")]
    [InlineData("missing-date")]
    [InlineData("future-date")]
    [InlineData("before-looking")]
    [InlineData("no-contact-attendance")]
    [InlineData("attendance-before-end")]
    [InlineData("attendance-unknown-end")]
    [InlineData("attendance-no-agreement")]
    public async Task InvalidCheckInDoesNotWriteOrCount(string condition)
    {
        store.Interests[(user.Id, item.Id)] = new() { UserId = user.Id, EventId = item.Id };
        CheckInInput input = new(true, DateOnly.FromDateTime(now.DateTime), null, null, null);
        input = condition switch
        {
            "missing-answer" => input with { Contacted = null },
            "missing-date" => input with { FirstContactDate = null },
            "future-date" => input with { FirstContactDate = DateOnly.FromDateTime(now.AddDays(1).DateTime) },
            "before-looking" => input with { FirstContactDate = DateOnly.FromDateTime(now.AddDays(-2).DateTime) },
            "no-contact-attendance" => input with { Contacted = false, FirstContactDate = null, Agreed = true, AttendedTogether = true },
            "attendance-before-end" or "attendance-unknown-end" => input with { Agreed = true, AttendedTogether = true },
            "attendance-no-agreement" => input with { Agreed = false, AttendedTogether = true },
            _ => input
        };
        if (condition == "no-interest") store.Interests.Clear();
        if (condition == "attendance-unknown-end") item.EndsAt = null;
        Assert.False((await new CheckInService(store, Clock).SaveAsync(user.Id, item.Id, input)).Success);
        Assert.Empty(store.CheckIns); Assert.Empty(store.Usage);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
}
