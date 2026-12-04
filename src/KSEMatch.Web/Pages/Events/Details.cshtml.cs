using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using KSEMatch.Application.Services.Implementation;
using Microsoft.AspNetCore.Mvc;

namespace KSEMatch.Web.Pages.Events;

public sealed class DetailsModel : EventPageModel
{
    public CommunityEvent Event { get; private set; } = null!;
    public IReadOnlyList<PublicProfile> People { get; private set; } = [];
    public bool Interested { get; private set; }
    public bool CanCheckIn { get; private set; }
    public PublicProfile? Creator { get; private set; }
    public bool IsCreator => Event.CreatorId == ActorId;
    public Guid CurrentUserId => ActorId;
    public bool FeedbackOpen => FeedbackService.CanGiveFeedback(Event, Clock.GetUtcNow());
    public bool CanContact => !Event.IsCancelled && !FeedbackService.HasEnded(Event, Clock.GetUtcNow());
    public bool CanJoin => !Event.IsCancelled && !(Event.StartsAt <= Clock.GetUtcNow()) && !FeedbackService.HasEnded(Event, Clock.GetUtcNow());
    public string? Error { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        var result = await LoadAsync(id, ct);
        if (result is not null) return result;
        await Store.RecordUsageAsync(ActorId, id, "event_opened", Clock.GetUtcNow(), ct);
        return Page();
    }

    public async Task<IActionResult> OnPostInterestAsync(Guid id, bool interested, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var result = await HttpContext.RequestServices.GetRequiredService<IEventFlowService>().SetInterestAsync(ActorId, id, interested, ct);
        if (result.Success) return RedirectToPage(new { id });
        Error = result.Error;
        return await LoadAsync(id, ct) ?? Page();
    }

    public async Task<IActionResult> OnPostContactAsync(Guid id, Guid personId, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var url = await HttpContext.RequestServices.GetRequiredService<IEventFlowService>().ContactAsync(ActorId, id, personId, ct);
        // Keep the POST redirect on our origin. The next page provides explicit
        // app/web anchors, so opening a native protocol remains a user gesture.
        return url is null ? NotFound() : RedirectToPage("/People/Contact", new { eventId = id, personId });
    }

    private async Task<IActionResult?> LoadAsync(Guid id, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var item = await Store.GetEventAsync(id, ct);
        if (item is null || !item.IsPublished) return NotFound();
        Event = item;
        if (item.CreatorId is { } creatorId)
        {
            var creator = await Store.GetUserAsync(creatorId, ct);
            if (creator is null || creator.IsDisabled || (!creator.IsPublished && creatorId != ActorId)) return NotFound();
            if (creator.IsPublished) Creator = new(creator.Id, creator.DisplayName, creator.SlackMemberId);
        }
        People = await Store.InterestedPeopleAsync(id, ct);
        Interested = await Store.HasInterestAsync(ActorId, id, true, ct);
        CanCheckIn = !item.IsCancelled && await Store.IsFeedbackParticipantAsync(ActorId, id, ct);
        return null;
    }
}
