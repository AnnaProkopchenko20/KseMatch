using KSEMatch.Application.Models;
using KSEMatch.Application.Settings;

namespace KSEMatch.Application.Services.Implementation;

public sealed class EventFlowService(IEventFlowStore store, EventFlowSettings settings, TimeProvider clock)
{
    public async Task<FlowResult> SetInterestAsync(Guid actorId, Guid eventId, bool interested, CancellationToken ct = default)
    {
        var user = await store.GetUserAsync(actorId, ct);
        if (user is null || user.IsDisabled) return FlowResult.Invalid("Please sign in again.");
        var item = await store.GetEventAsync(eventId, ct);
        if (item is null || !item.IsPublished) return FlowResult.Invalid("This event is unavailable.");
        if (interested)
        {
            if (!user.IsPublished || settings.ProfileUrl(user.SlackMemberId) is null)
                return FlowResult.Invalid("Save and publish your name and Slack contact before joining an event.");
            if (item.IsCancelled || item.StartsAt is null || item.StartsAt <= clock.GetUtcNow())
                return FlowResult.Invalid("This event is cancelled or has already started.");
        }
        await store.SetInterestAsync(actorId, eventId, interested, clock.GetUtcNow(), ct);
        return FlowResult.Ok();
    }

    public async Task<string?> ContactAsync(Guid actorId, Guid eventId, Guid personId, CancellationToken ct = default)
    {
        var actor = await store.GetUserAsync(actorId, ct);
        var item = await store.GetEventAsync(eventId, ct);
        if (actor is null || actor.IsDisabled || actorId == personId || item is null || !item.IsPublished ||
            item.IsCancelled || item.EndsAt is null || item.EndsAt <= clock.GetUtcNow()) return null;
        var person = (await store.InterestedPeopleAsync(eventId, ct)).FirstOrDefault(p => p.Id == personId);
        var url = person is null ? null : settings.ProfileUrl(person.SlackMemberId);
        if (url is null) return null;
        await store.RecordUsageAsync(actorId, eventId, "contact_attempt", clock.GetUtcNow(), ct);
        return url;
    }
}
