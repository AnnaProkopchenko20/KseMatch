using KSEMatch.Application.Models;
using KSEMatch.Application.Settings;
using KSEMatch.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace KSEMatch.Web.Pages.People;

public sealed class DetailsModel : EventPageModel
{
    public PublicProfile Profile { get; private set; } = null!;
    public string? SlackUrl { get; private set; }
    public string? SlackAppUrl { get; private set; }
    public Guid? EventId { get; private set; }
    public bool IsOwnProfile => Profile.Id == ActorId;
    public string Initial => string.IsNullOrWhiteSpace(Profile.DisplayName) ? "?" : System.Globalization.StringInfo.GetNextTextElement(Profile.DisplayName.Trim()).ToUpperInvariant();
    public async Task<IActionResult> OnGetAsync(Guid id, Guid? eventId, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var user = await Store.GetUserAsync(id, ct);
        if (user is null || !user.IsPublished || user.IsDisabled) return NotFound();
        Profile = new(user.Id, user.DisplayName, user.SlackMemberId);
        if (eventId is { } itemId && (await Store.GetEventAsync(itemId, ct)) is { IsPublished: true })
        {
            EventId = itemId;
            SlackUrl = await HttpContext.RequestServices.GetRequiredService<IEventFlowService>().ContactUrlAsync(ActorId, itemId, id, ct);
            if (SlackUrl is not null) SlackAppUrl = HttpContext.RequestServices.GetRequiredService<EventFlowSettings>().AppContactUrl(user.SlackMemberId);
        }
        return Page();
    }

    public async Task<IActionResult> OnPostContactAsync(Guid id, Guid eventId, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var url = await HttpContext.RequestServices.GetRequiredService<IEventFlowService>().ContactAsync(ActorId, eventId, id, ct);
        return url is null ? NotFound() : new NoContentResult();
    }
}
