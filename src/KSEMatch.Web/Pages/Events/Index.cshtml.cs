using KSEMatch.Application.Models;
using Microsoft.AspNetCore.Mvc;

namespace KSEMatch.Web.Pages.Events;

public sealed class IndexModel : EventPageModel
{
    public IReadOnlyList<EventSummary> Events { get; private set; } = [];
    [BindProperty(SupportsGet = true)] public bool Past { get; set; }
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        Events = await Store.ListEventsAsync(ActorId, Past, Clock.GetUtcNow(), ct);
        await Store.RecordUsageAsync(ActorId, null, "events_opened", Clock.GetUtcNow(), ct);
        return Page();
    }
}
