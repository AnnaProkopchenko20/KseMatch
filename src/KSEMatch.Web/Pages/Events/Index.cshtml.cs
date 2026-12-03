using KSEMatch.Application.Models;
using Microsoft.AspNetCore.Mvc;
using KSEMatch.Application.Services;

namespace KSEMatch.Web.Pages.Events;

public sealed class IndexModel : EventPageModel
{
    public IReadOnlyList<EventSummary> Events { get; private set; } = [];
    [BindProperty(SupportsGet = true)] public bool Past { get; set; }
    [BindProperty(SupportsGet = true)] public bool AllFeedback { get; set; }
    public IReadOnlyList<CommunityEvent> PendingFeedback { get; private set; } = [];
    public bool OfferTour { get; private set; }
    [BindProperty(SupportsGet = true)] public bool Tour { get; set; }
    public Guid CurrentUserId => ActorId;
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        Events = await Store.ListEventsAsync(ActorId, Past, Clock.GetUtcNow(), ct);
        PendingFeedback = await HttpContext.RequestServices.GetRequiredService<IFeedbackService>().PendingAsync(ActorId, ct);
        OfferTour = (await Store.GetUserAsync(ActorId, ct))?.TourVersion < 1;
        await Store.RecordUsageAsync(ActorId, null, "events_opened", Clock.GetUtcNow(), ct);
        return Page();
    }
    public Task<IActionResult> OnPostSnoozeAsync(Guid eventId, CancellationToken ct) => SetPromptAsync(eventId, false, ct);
    public Task<IActionResult> OnPostDismissAsync(Guid eventId, CancellationToken ct) => SetPromptAsync(eventId, true, ct);
    public async Task<IActionResult> OnPostTourSeenAsync(CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        await HttpContext.RequestServices.GetRequiredService<ICommunityPostStore>().SetTourSeenAsync(ActorId, ct);
        if (Request.Headers.Accept.ToString().Contains("application/json", StringComparison.OrdinalIgnoreCase)) return new JsonResult(new { ok = true });
        return RedirectToPage();
    }
    private async Task<IActionResult> SetPromptAsync(Guid eventId, bool dismiss, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var result = await HttpContext.RequestServices.GetRequiredService<IFeedbackService>().SetPromptAsync(ActorId, eventId, dismiss, ct);
        if (!result.Success) return BadRequest(result.Error ?? "This feedback reminder is unavailable.");
        TempData["Notice"] = dismiss ? "Reminder dismissed. You can still give feedback from the event page." : "We'll remind you again in 24 hours.";
        return RedirectToPage(new { past = Past, allFeedback = AllFeedback });
    }
}
