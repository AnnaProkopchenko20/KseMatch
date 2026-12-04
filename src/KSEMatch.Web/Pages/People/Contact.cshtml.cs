using KSEMatch.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace KSEMatch.Web.Pages.People;

public sealed class ContactModel : EventPageModel
{
    // Compatibility for links from the previous release; no second screen.
    public async Task<IActionResult> OnGetAsync(Guid eventId, Guid personId, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var url = await HttpContext.RequestServices.GetRequiredService<IEventFlowService>().ContactUrlAsync(ActorId, eventId, personId, ct);
        if (url is null) return NotFound();
        return RedirectToPage("/People/Details", new { id = personId, eventId });
    }
}
