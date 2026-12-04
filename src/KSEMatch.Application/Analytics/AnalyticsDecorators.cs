using KSEMatch.Application.Models;
using KSEMatch.Application.Services;

namespace KSEMatch.Application.Analytics;

public sealed class AnalyticsEventFlowService(IEventFlowService inner, IProductAnalytics analytics, TimeProvider clock) : IEventFlowService
{
    public Task<string?> ContactUrlAsync(Guid actorId, Guid eventId, Guid personId, CancellationToken ct = default)
        => inner.ContactUrlAsync(actorId, eventId, personId, ct);

    public async Task<InterestChangeResult> SetInterestAsync(Guid actorId, Guid eventId, bool interested, CancellationToken ct = default)
    {
        var result = await inner.SetInterestAsync(actorId, eventId, interested, ct);
        if (result.Success && result.Changed)
            analytics.TryCapture(new(interested ? ProductEvent.InterestJoined : ProductEvent.InterestWithdrawn,
                actorId, clock.GetUtcNow(), eventId));
        return result;
    }

    public async Task<string?> ContactAsync(Guid actorId, Guid eventId, Guid personId, CancellationToken ct = default)
    {
        var result = await inner.ContactAsync(actorId, eventId, personId, ct);
        if (result is not null)
            analytics.TryCapture(new(ProductEvent.ContactAttempt, actorId, clock.GetUtcNow(), eventId));
        return result;
    }
}

public sealed class AnalyticsProfileService(IProfileService inner, IProductAnalytics analytics, TimeProvider clock) : IProfileService
{
    public async Task<FlowResult> SaveAsync(Guid actorId, string displayName, bool publish, CancellationToken ct = default)
    {
        var result = await inner.SaveAsync(actorId, displayName, publish, ct);
        if (result.Success)
            analytics.TryCapture(new(ProductEvent.ProfileSaved, actorId, clock.GetUtcNow(), Published: publish));
        return result;
    }
}

public sealed class AnalyticsCheckInService(ICheckInService inner, IProductAnalytics analytics, TimeProvider clock) : ICheckInService
{
    public async Task<FlowResult> SaveAsync(Guid actorId, Guid eventId, CheckInInput input, CancellationToken ct = default)
    {
        var result = await inner.SaveAsync(actorId, eventId, input, ct);
        if (result.Success && input.Contacted is { } contacted)
            analytics.TryCapture(new(ProductEvent.CheckInSaved, actorId, clock.GetUtcNow(), eventId,
                Answers: new(contacted, contacted ? input.Agreed : null, input.AttendedTogether, input.Helped)));
        return result;
    }
}

public sealed class AnalyticsFeedbackService(IFeedbackService inner, IProductAnalytics analytics, TimeProvider clock) : IFeedbackService
{
    public async Task<FeedbackResult> SaveAsync(Guid actorId, Guid eventId, FeedbackInput input, CancellationToken ct = default)
    {
        var result = await inner.SaveAsync(actorId, eventId, input, ct);
        if (result.Success && result.Changed && input.AttendanceOutcome is { } outcome && input.Contacted is { } contacted)
            analytics.TryCapture(new(ProductEvent.FeedbackSubmitted, actorId, clock.GetUtcNow(), eventId,
                Feedback: new(outcome, contacted, contacted ? input.Agreed : null,
                    outcome == AttendanceOutcome.WithKseMatchCompany ? input.ExperienceRating : null,
                    input.HelpfulnessRating, result.Revision, result.IsUpdate)));
        return result;
    }
    public Task<FlowResult> SetPromptAsync(Guid actorId, Guid eventId, bool dismiss, CancellationToken ct = default)
        => inner.SetPromptAsync(actorId, eventId, dismiss, ct);
    public Task<IReadOnlyList<CommunityEvent>> PendingAsync(Guid actorId, CancellationToken ct = default) => inner.PendingAsync(actorId, ct);
}

public sealed class AnalyticsCommunityPostService(ICommunityPostService inner, IProductAnalytics analytics, TimeProvider clock) : ICommunityPostService
{
    public async Task<PostResult> SaveAsync(Guid actorId, Guid postId, PostInput input, Stream? poster, CancellationToken ct = default)
    {
        var result = await inner.SaveAsync(actorId, postId, input, poster, ct);
        if (result.Success && result.Changed)
        {
            analytics.TryCapture(new(input.ExpectedRevision == 0 ? ProductEvent.PostPublished : ProductEvent.PostUpdated, actorId, clock.GetUtcNow(), postId));
            if (result.InterestChangedTo is { } interested)
                analytics.TryCapture(new(interested ? ProductEvent.InterestJoined : ProductEvent.InterestWithdrawn, actorId, clock.GetUtcNow(), postId));
        }
        return result;
    }
    public async Task<PostResult> ActAsync(Guid actorId, Guid postId, PostAction action, int revision, CancellationToken ct = default)
    {
        var result = await inner.ActAsync(actorId, postId, action, revision, ct);
        if (result.Success && result.Changed)
            analytics.TryCapture(new(action == PostAction.Cancel ? ProductEvent.PostCancelled : ProductEvent.PostFinished, actorId, clock.GetUtcNow(), postId));
        return result;
    }
}
