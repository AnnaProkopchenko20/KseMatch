using KSEMatch.Application.Models;

namespace KSEMatch.Application.Services.Implementation;

public sealed class CheckInService(IEventFlowStore store, TimeProvider clock) : ICheckInService
{
    private static readonly TimeZoneInfo Kyiv = CommunityTime.Kyiv;

    public async Task<FlowResult> SaveAsync(Guid actorId, Guid eventId, CheckInInput input, CancellationToken ct = default)
    {
        var user = await store.GetUserAsync(actorId, ct);
        var item = await store.GetEventAsync(eventId, ct);
        if (user is null || user.IsDisabled) return FlowResult.Invalid("Please sign in again.");
        if (item is null || !item.IsPublished || !await store.IsFeedbackParticipantAsync(actorId, eventId, ct))
            return FlowResult.Invalid("Check in for an event you joined or contacted someone about.");
        if (input.Contacted is null) return FlowResult.Invalid("Tell us whether you made or received contact.");
        if (input.Contacted == true)
        {
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Kyiv).DateTime);
            var earliest = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(user.FirstLookingAt ?? user.CreatedAt, Kyiv).DateTime);
            if (input.FirstContactDate is null || input.FirstContactDate < earliest || input.FirstContactDate > today)
                return FlowResult.Invalid("Enter the first contact date between when you started looking and today.");
        }
        else
        {
            // Hidden contact fields can retain values after Yes -> No, including without JS.
            input = input with { FirstContactDate = null, Agreed = null };
            if (input.AttendedTogether == true || input.Helped == true)
                return FlowResult.Invalid("Contact is required before reporting an agreement or attending together.");
        }
        if (input.AttendedTogether == true && input.Agreed != true)
            return FlowResult.Invalid("An agreement is required before reporting that you attended together.");
        if (input.AttendedTogether is not null && (item.EndsAt is null || item.EndsAt > clock.GetUtcNow()))
            return FlowResult.Invalid("Report attendance after the event has ended. You can save contact and agreement now.");
        var saved = await store.SaveCheckInAsync(new EventCheckIn
        {
            UserId = actorId, EventId = eventId, Contacted = input.Contacted.Value,
            FirstContactDate = input.FirstContactDate, Agreed = input.Agreed,
            AttendedTogether = input.AttendedTogether, Helped = input.Helped, UpdatedAt = clock.GetUtcNow()
        }, ct);
        return saved ? FlowResult.Ok() : FlowResult.Invalid("Final feedback was already saved. Reload the feedback form to edit it.");
    }
}
