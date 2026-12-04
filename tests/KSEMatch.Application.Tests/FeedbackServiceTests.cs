using KSEMatch.Application.Analytics;
using KSEMatch.Application.Models;
using KSEMatch.Application.Services.Implementation;
using KSEMatch.TestSupport;

namespace KSEMatch.Application.Tests;

public sealed class FeedbackServiceTests
{
    private readonly MemoryEventFlowStore store = new();
    private readonly Clock clock = new();
    private readonly UserAccount actor = new() { Id = Guid.NewGuid(), CreatedAt = DateTimeOffset.UtcNow.AddDays(-3) };
    private readonly CommunityEvent item = new() { Id = Guid.NewGuid(), IsPublished = true, EndsAt = DateTimeOffset.UtcNow.AddHours(-1) };
    private FeedbackService Service => new(store, clock);
    private static FeedbackInput Input => new(false, null, null, AttendanceOutcome.DidNotAttend, null, 1, "  Useful feedback  ", 0, Guid.NewGuid());
    public FeedbackServiceTests()
    {
        store.Users.Add(actor.Id, actor); store.Events.Add(item.Id, item);
        store.Interests.Add((actor.Id, item.Id), new() { UserId = actor.Id, EventId = item.Id, IsActive = false });
    }

    [Theory]
    [InlineData("outsider")][InlineData("disabled")][InlineData("future")][InlineData("start-today")][InlineData("undated")][InlineData("cancelled")][InlineData("draft")]
    public async Task IneligibleFinalFeedbackCannotBeSavedOrPrompted(string condition)
    {
        if (condition == "outsider") store.Interests.Clear();
        if (condition == "disabled") actor.IsDisabled = true;
        if (condition == "future") item.EndsAt = clock.GetUtcNow().AddDays(1);
        if (condition == "start-today") { item.EndsAt = null; item.StartsAt = CommunityTime.StartOfDayUtc(clock.GetUtcNow()); }
        if (condition == "undated") { item.EndsAt = null; item.StartsAt = null; }
        if (condition == "cancelled") item.IsCancelled = true;
        if (condition == "draft") item.IsPublished = false;
        Assert.False((await Service.SaveAsync(actor.Id, item.Id, Input)).Success);
        Assert.False((await Service.SetPromptAsync(actor.Id, item.Id, false)).Success);
        Assert.Empty(await Service.PendingAsync(actor.Id)); Assert.Empty(store.CheckIns);
    }

    [Theory]
    [InlineData("2026-12-06T23:45:00+02:00", "2026-12-06T23:59:59+02:00", false)]
    [InlineData("2026-12-06T23:45:00+02:00", "2026-12-07T00:00:00+02:00", true)]
    [InlineData("2026-12-06T22:00:00Z", "2026-12-06T22:30:00Z", false)]
    [InlineData("2026-07-06T23:45:00+03:00", "2026-07-06T20:59:59Z", false)]
    [InlineData("2026-07-06T23:45:00+03:00", "2026-07-06T21:00:00Z", true)]
    [InlineData("2026-03-29T00:00:00+02:00", "2026-03-29T20:59:59Z", false)]
    [InlineData("2026-03-29T00:00:00+02:00", "2026-03-29T21:00:00Z", true)]
    [InlineData("2026-10-25T00:00:00+03:00", "2026-10-25T21:59:59Z", false)]
    [InlineData("2026-10-25T00:00:00+03:00", "2026-10-25T22:00:00Z", true)]
    public void MissingEndOpensFeedbackAtTheNextKyivMidnightIncludingDst(string start, string now, bool expected)
    {
        item.EndsAt = null; item.StartsAt = DateTimeOffset.Parse(start);
        Assert.Equal(expected, FeedbackService.CanGiveFeedback(item, DateTimeOffset.Parse(now)));
        Assert.Null(item.EndsAt); Assert.Null(item.OutcomeConfirmedEndedAt);
    }

    [Fact]
    public void ExplicitOvernightEndOverridesFallbackAndManualFinishCanOpenEarlier()
    {
        item.StartsAt = DateTimeOffset.Parse("2026-12-06T23:00:00+02:00");
        item.EndsAt = DateTimeOffset.Parse("2026-12-07T02:00:00+02:00");
        Assert.False(FeedbackService.CanGiveFeedback(item, DateTimeOffset.Parse("2026-12-07T00:00:00+02:00")));
        Assert.True(FeedbackService.CanGiveFeedback(item, item.EndsAt.Value));
        item.EndsAt = null; item.OutcomeConfirmedEndedAt = DateTimeOffset.Parse("2026-12-06T23:30:00+02:00");
        Assert.True(FeedbackService.CanGiveFeedback(item, item.OutcomeConfirmedEndedAt.Value));
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task PreviousDayStartOpensReminderAndAllowsSavingForCuratedAndUserPosts(bool userOwned)
    {
        item.EndsAt = null; item.StartsAt = CommunityTime.StartOfDayUtc(clock.GetUtcNow()).AddMinutes(-1);
        item.CreatorId = userOwned ? actor.Id : null;
        Assert.Single(await Service.PendingAsync(actor.Id));
        Assert.True((await Service.SaveAsync(actor.Id, item.Id, Input)).Success);
        Assert.Equal(1, store.CheckIns[(actor.Id, item.Id)].FeedbackRevision);
        Assert.Empty(await Service.PendingAsync(actor.Id));
        Assert.Null(item.EndsAt); Assert.Null(item.OutcomeConfirmedEndedAt);
    }

    [Fact]
    public async Task ContactOnlyActorCanSubmitAfterExplicitEndConfirmationWithoutPublishingProfile()
    {
        store.Interests.Clear(); item.EndsAt = null; item.OutcomeConfirmedEndedAt = clock.GetUtcNow();
        await store.RecordUsageAsync(actor.Id, item.Id, "contact_attempt", clock.GetUtcNow());
        Assert.Single(await Service.PendingAsync(actor.Id));
        Assert.True((await Service.SaveAsync(actor.Id, item.Id, Input)).Success);
        var saved = store.CheckIns[(actor.Id, item.Id)];
        Assert.Equal(AttendanceOutcome.DidNotAttend, saved.AttendanceOutcome);
        Assert.Equal(1, saved.HelpfulnessRating); Assert.Null(saved.Agreed);
        Assert.Equal("Useful feedback", saved.ImprovementComment);
        Assert.Empty(await Service.PendingAsync(actor.Id));
    }

    [Fact]
    public async Task SnoozeExpiresDismissalPersistsAndPartialCheckInDoesNotSuppressPrompt()
    {
        await store.SaveCheckInAsync(new() { UserId = actor.Id, EventId = item.Id, Contacted = false, UpdatedAt = clock.GetUtcNow() });
        Assert.Single(await Service.PendingAsync(actor.Id));
        Assert.True((await Service.SetPromptAsync(actor.Id, item.Id, false)).Success);
        Assert.Empty(await Service.PendingAsync(actor.Id));
        clock.Advance(TimeSpan.FromHours(24)); Assert.Single(await Service.PendingAsync(actor.Id));
        await Service.SetPromptAsync(actor.Id, item.Id, true);
        await Service.SetPromptAsync(actor.Id, item.Id, false); // A stale Later action cannot undo dismissal.
        clock.Advance(TimeSpan.FromDays(2)); Assert.Empty(await Service.PendingAsync(actor.Id));
        Assert.True((await Service.SaveAsync(actor.Id, item.Id, Input)).Success); // Direct form stays available.
    }

    [Theory]
    [InlineData("missing-outcome")][InlineData("unknown-outcome")][InlineData("no-contact-together")]
    [InlineData("no-agreement-together")][InlineData("rating")][InlineData("long-comment")][InlineData("future-date")]
    public async Task InvalidAnswersAreRejected(string condition)
    {
        var value = Input;
        value = condition switch
        {
            "missing-outcome" => value with { AttendanceOutcome = null },
            "unknown-outcome" => value with { AttendanceOutcome = (AttendanceOutcome)99 },
            "no-contact-together" => value with { AttendanceOutcome = AttendanceOutcome.WithKseMatchCompany },
            "no-agreement-together" => value with { Contacted = true, Agreed = false, AttendanceOutcome = AttendanceOutcome.WithKseMatchCompany },
            "rating" => value with { HelpfulnessRating = 6 },
            "long-comment" => value with { ImprovementComment = new string('x', 1001) },
            "future-date" => value with { Contacted = true, FirstContactDate = DateOnly.FromDateTime(clock.GetUtcNow().AddDays(2).DateTime) },
            _ => value
        };
        Assert.False((await Service.SaveAsync(actor.Id, item.Id, value)).Success); Assert.Empty(store.CheckIns);
    }

    [Fact]
    public async Task RevisionChecksRetriesAndPartialWritesPreserveOneCurrentResponse()
    {
        var value = Input with { Contacted = true, Agreed = true, AttendanceOutcome = AttendanceOutcome.WithKseMatchCompany, ExperienceRating = 5 };
        Assert.True((await Service.SaveAsync(actor.Id, item.Id, value)).Changed);
        var firstTime = store.CheckIns[(actor.Id, item.Id)].FeedbackSubmittedAt;
        Assert.False((await Service.SaveAsync(actor.Id, item.Id, value)).Changed);
        Assert.False((await Service.SaveAsync(actor.Id, item.Id, value with { RequestId = Guid.NewGuid() })).Success);
        clock.Advance(TimeSpan.FromHours(1));
        var edit = await Service.SaveAsync(actor.Id, item.Id, value with
        { ExpectedRevision = 1, RequestId = Guid.NewGuid(), Contacted = false, AttendanceOutcome = AttendanceOutcome.AttendedAlone });
        Assert.True(edit.IsUpdate); Assert.Equal(2, edit.Revision);
        var saved = Assert.Single(store.CheckIns).Value;
        Assert.Equal(firstTime, saved.FeedbackSubmittedAt); Assert.Null(saved.Agreed); Assert.Null(saved.ExperienceRating);
        Assert.False(await store.SaveCheckInAsync(new() { UserId = actor.Id, EventId = item.Id }));
        Assert.Equal(AttendanceOutcome.AttendedAlone, saved.AttendanceOutcome);
        Assert.Equal(2, store.Usage.Count(u => u.Action == "feedback_submitted"));
    }

    [Fact]
    public async Task AnalyticsCountsOnlyCommittedFinalRevisionsAndCannotBreakSaving()
    {
        var recorder = new Recorder(); var service = new AnalyticsFeedbackService(Service, recorder, clock);
        var value = Input;
        Assert.True((await service.SaveAsync(actor.Id, item.Id, value)).Success);
        await service.SaveAsync(actor.Id, item.Id, value);
        Assert.Single(recorder.Events); Assert.Equal(ProductEvent.FeedbackSubmitted, recorder.Events[0].Type);
        Assert.Equal(1, recorder.Events[0].Feedback!.Revision);
        recorder.Throw = true;
        Assert.True((await service.SaveAsync(actor.Id, item.Id, value with { ExpectedRevision = 1, RequestId = Guid.NewGuid() })).Success);
        Assert.Equal(2, store.CheckIns[(actor.Id, item.Id)].FeedbackRevision);
    }

    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => now;
        public void Advance(TimeSpan delta) => now += delta;
    }
    private sealed class Recorder : IProductAnalytics
    {
        public bool Throw { get; set; }
        public List<ProductAnalyticsEvent> Events { get; } = [];
        public void Capture(ProductAnalyticsEvent value) { if (Throw) throw new Exception("Unavailable"); Events.Add(value); }
    }
}
