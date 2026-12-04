using KSEMatch.Application.Models;

namespace KSEMatch.Application.Services.Implementation;

public sealed class FeedbackService(IEventFlowStore store, TimeProvider clock) : IFeedbackService
{
    public static bool HasRecordedEnd(CommunityEvent item, DateTimeOffset now) =>
        item.EndsAt <= now || item.OutcomeConfirmedEndedAt <= now;

    public static bool HasEnded(CommunityEvent item, DateTimeOffset now) =>
        HasRecordedEnd(item, now) ||
        // Feedback can open after the start's Kyiv calendar day while the end time remains unknown.
        (item.EndsAt is null && item.StartsAt < CommunityTime.StartOfDayUtc(now));
    public static bool CanGiveFeedback(CommunityEvent item, DateTimeOffset now) =>
        item.IsPublished && !item.IsCancelled && HasEnded(item, now);

    public async Task<FeedbackResult> SaveAsync(Guid actorId, Guid eventId, FeedbackInput input, CancellationToken ct = default)
    {
        var user = await store.GetUserAsync(actorId, ct);
        var item = await store.GetEventAsync(eventId, ct);
        var now = clock.GetUtcNow();
        if (user is null || user.IsDisabled) return FeedbackResult.Invalid("Please sign in again.");
        if (item is null || !CanGiveFeedback(item, now) || !await store.IsFeedbackParticipantAsync(actorId, eventId, ct))
            return FeedbackResult.Invalid("Feedback opens after an event you joined or contacted someone about has ended.");
        if (input.Contacted is null) return FeedbackResult.Invalid("Tell us whether you made or received contact.");
        if (input.AttendanceOutcome is null || !Enum.IsDefined(input.AttendanceOutcome.Value))
            return FeedbackResult.Invalid("Choose what happened on the day.");
        if (input.ExpectedRevision < 0 || input.RequestId == Guid.Empty)
            return FeedbackResult.Invalid("Refresh the form and try again.");
        var together = input.AttendanceOutcome == AttendanceOutcome.WithKseMatchCompany;
        if (together && (input.Contacted != true || input.Agreed != true))
            return FeedbackResult.Invalid("Attending with KSEMatch company requires contact and an agreement to go together.");
        if ((together && (input.ExperienceRating is < 1 or > 5)) || input.HelpfulnessRating is < 1 or > 5)
            return FeedbackResult.Invalid("Ratings must be between 1 and 5, or left unanswered.");
        var comment = input.ImprovementComment?.Trim();
        if (comment?.Length > 1000) return FeedbackResult.Invalid("Keep your comment within 1000 characters.");
        var contacted = input.Contacted.Value;
        var date = contacted ? input.FirstContactDate : null;
        if (date is { } contactDate)
        {
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, CommunityTime.Kyiv).DateTime);
            var earliest = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(user.FirstLookingAt ?? user.CreatedAt, CommunityTime.Kyiv).DateTime);
            if (contactDate < earliest || contactDate > today)
                return FeedbackResult.Invalid("Enter a contact date between when you started looking and today, or leave it blank.");
        }
        var result = await store.SaveFeedbackAsync(new EventCheckIn
        {
            UserId = actorId, EventId = eventId, Contacted = contacted, FirstContactDate = date,
            Agreed = contacted ? input.Agreed : null, AttendedTogether = together,
            AttendanceOutcome = input.AttendanceOutcome, ExperienceRating = together ? input.ExperienceRating : null,
            HelpfulnessRating = input.HelpfulnessRating, ImprovementComment = string.IsNullOrEmpty(comment) ? null : comment,
            UpdatedAt = now, FeedbackSubmittedAt = now, FeedbackUpdatedAt = now, LastFeedbackRequestId = input.RequestId
        }, input.ExpectedRevision, ct);
        if (result.Status == FeedbackWriteStatus.Conflict)
            return FeedbackResult.Invalid("Your answers changed in another tab. Reload this page before editing again.");
        return new(true, result.Status == FeedbackWriteStatus.Saved, result.Revision, result.Revision > 1);
    }

    public async Task<IReadOnlyList<CommunityEvent>> PendingAsync(Guid actorId, CancellationToken ct = default)
    {
        var user = await store.GetUserAsync(actorId, ct);
        return user is null || user.IsDisabled ? [] : await store.PendingFeedbackAsync(actorId, clock.GetUtcNow(), ct);
    }

    public async Task<FlowResult> SetPromptAsync(Guid actorId, Guid eventId, bool dismiss, CancellationToken ct = default)
    {
        var user = await store.GetUserAsync(actorId, ct);
        var item = await store.GetEventAsync(eventId, ct);
        var now = clock.GetUtcNow();
        if (user is null || user.IsDisabled || item is null || !CanGiveFeedback(item, now) ||
            !await store.IsFeedbackParticipantAsync(actorId, eventId, ct)) return FlowResult.Invalid("This feedback reminder is unavailable.");
        await store.SaveFeedbackPromptAsync(new()
        {
            UserId = actorId, EventId = eventId,
            SnoozedUntil = dismiss ? null : now.AddHours(24), DismissedAt = dismiss ? now : null
        }, ct);
        return FlowResult.Ok();
    }
}
