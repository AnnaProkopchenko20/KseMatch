using KSEMatch.Application.Services;
using KSEMatch.Application.Settings;
using Microsoft.AspNetCore.Mvc;

namespace KSEMatch.Web.Pages.People;

public sealed class ContactModel : EventPageModel
{
    public Guid EventId { get; private set; }
    public string DisplayName { get; private set; } = "";
    public string MemberId { get; private set; } = "";
    public string WebUrl { get; private set; } = "";
    public string? AppUrl { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid eventId, Guid personId, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var url = await HttpContext.RequestServices.GetRequiredService<IEventFlowService>().ContactUrlAsync(ActorId, eventId, personId, ct);
        if (url is null) return NotFound();
        var person = await Store.GetUserAsync(personId, ct);
        if (person is null || !person.IsPublished || person.IsDisabled) return NotFound();
        EventId = eventId; DisplayName = person.DisplayName; MemberId = person.SlackMemberId; WebUrl = url;
        AppUrl = HttpContext.RequestServices.GetRequiredService<EventFlowSettings>().AppContactUrl(MemberId);
        return Page();
    }
}
