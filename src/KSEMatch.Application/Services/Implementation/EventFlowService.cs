using KSEMatch.Application.Models;
using KSEMatch.Application.Settings;

namespace KSEMatch.Application.Services.Implementation;

public sealed class EventFlowService(IEventFlowStore store, EventFlowSettings settings, TimeProvider clock) : IEventFlowService
{
    public async Task<InterestChangeResult> SetInterestAsync(Guid actorId, Guid eventId, bool interested, CancellationToken ct = default)
    {
        var user = await store.GetUserAsync(actorId, ct);
        if (user is null || user.IsDisabled) return InterestChangeResult.Invalid("Please sign in again.");
        var item = await store.GetEventAsync(eventId, ct);
        if (item is null || !item.IsPublished) return InterestChangeResult.Invalid("This event is unavailable.");
        if (interested)
        {
            if (item.CreatorId is { } creatorId)
            {
                var creator = await store.GetUserAsync(creatorId, ct);
                if (creator is null || !creator.IsPublished || creator.IsDisabled) return InterestChangeResult.Invalid("This plan is unavailable.");
            }
            if (!user.IsPublished || settings.ProfileUrl(user.SlackMemberId) is null)
                return InterestChangeResult.Invalid("Save and publish your name and Slack contact before joining an event.");
            if (item.IsCancelled || item.StartsAt <= clock.GetUtcNow() || item.EndsAt <= clock.GetUtcNow() || item.OutcomeConfirmedEndedAt <= clock.GetUtcNow())
                return InterestChangeResult.Invalid("This event is cancelled or has already started.");
        }
        var changed = await store.SetInterestAsync(actorId, eventId, interested, clock.GetUtcNow(), ct);
        return new(true, changed);
    }

    public async Task<string?> ContactAsync(Guid actorId, Guid eventId, Guid personId, CancellationToken ct = default)
    {
        var url = await ContactUrlAsync(actorId, eventId, personId, ct);
        if (url is not null) await store.RecordUsageAsync(actorId, eventId, "contact_attempt", clock.GetUtcNow(), ct);
        return url;
    }

    public async Task<string?> ContactUrlAsync(Guid actorId, Guid eventId, Guid personId, CancellationToken ct = default)
    {
        var actor = await store.GetUserAsync(actorId, ct);
        var item = await store.GetEventAsync(eventId, ct);
        if (actor is null || actor.IsDisabled || actorId == personId || item is null || !item.IsPublished ||
            item.IsCancelled || FeedbackService.HasEnded(item, clock.GetUtcNow())) return null;
        PublicProfile? person;
        if (item.CreatorId is { } creatorId)
        {
            var creator = await store.GetUserAsync(creatorId, ct);
            if (creator is null || !creator.IsPublished || creator.IsDisabled) return null;
            person = creatorId == personId ? new(creator.Id, creator.DisplayName, creator.SlackMemberId)
                : (await store.InterestedPeopleAsync(eventId, ct)).FirstOrDefault(p => p.Id == personId);
        }
        else person = (await store.InterestedPeopleAsync(eventId, ct)).FirstOrDefault(p => p.Id == personId);
        var url = person is null ? null : settings.ProfileUrl(person.SlackMemberId);
        return url;
    }
}
