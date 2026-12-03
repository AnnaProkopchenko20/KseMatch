using KSEMatch.Application.Models;
using KSEMatch.Application.Settings;
using Microsoft.AspNetCore.Mvc;

namespace KSEMatch.Web.Pages.People;

public sealed class DetailsModel : EventPageModel
{
    public PublicProfile Profile { get; private set; } = null!;
    public string? SlackUrl { get; private set; }
    public Guid? EventId { get; private set; }
    public bool IsOwnProfile => Profile.Id == ActorId;
    public async Task<IActionResult> OnGetAsync(Guid id, Guid? eventId, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var user = await Store.GetUserAsync(id, ct);
        if (user is null || !user.IsPublished || user.IsDisabled) return NotFound();
        Profile = new(user.Id, user.DisplayName, user.SlackMemberId);
        SlackUrl = HttpContext.RequestServices.GetRequiredService<EventFlowSettings>().ProfileUrl(user.SlackMemberId);
        if (eventId is { } itemId && (await Store.GetEventAsync(itemId, ct)) is { IsPublished: true, IsCancelled: false } item &&
            !KSEMatch.Application.Services.Implementation.FeedbackService.HasEnded(item, Clock.GetUtcNow()) &&
            (item.CreatorId == id || await Store.HasInterestAsync(id, itemId, true, ct))) EventId = itemId;
        return Page();
    }
}
