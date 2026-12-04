using KSEMatch.Application.Models;
using Microsoft.AspNetCore.Mvc;
using KSEMatch.Application.Services;

namespace KSEMatch.Web.Pages.Events;

public sealed class IndexModel : EventPageModel
{
    public IReadOnlyList<EventSummary> Events { get; private set; } = [];
    [BindProperty(SupportsGet = true)] public bool Past { get; set; }
    [BindProperty(SupportsGet = true)] public bool AllFeedback { get; set; }
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty(SupportsGet = true)] public string? Place { get; set; }
    [BindProperty(SupportsGet = true)] public EventCategory? Category { get; set; }
    [BindProperty(SupportsGet = true)] public string? Person { get; set; }
    public bool HasFilters => Search is not null || Place is not null || Category is not null || Person is not null;
    public const int FilterTextLimit = 120;
    public IReadOnlyList<CommunityEvent> PendingFeedback { get; private set; } = [];
    public bool OfferTour { get; private set; }
    [BindProperty(SupportsGet = true)] public bool Tour { get; set; }
    public Guid CurrentUserId => ActorId;
    public Dictionary<string, string> FilterRoute(bool past, bool allFeedback)
    {
        var route = new Dictionary<string, string>();
        if (past) route["past"] = "true";
        if (allFeedback) route["allFeedback"] = "true";
        if (Search is not null) route["search"] = Search;
        if (Place is not null) route["place"] = Place;
        if (Category is { } category) route["category"] = category.ToString();
        if (Person is not null) route["person"] = Person;
        return route;
    }
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        Search = FilterText(Search); Place = FilterText(Place); Person = FilterText(Person);
        Events = await Store.ListEventsAsync(ActorId, Past, Clock.GetUtcNow(), ct, new(Search, Place, Category, Person));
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
        return RedirectToPage(new { past = Past, allFeedback = AllFeedback, Search, Place, Category, Person });
    }
    private async Task<IActionResult> SetPromptAsync(Guid eventId, bool dismiss, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var result = await HttpContext.RequestServices.GetRequiredService<IFeedbackService>().SetPromptAsync(ActorId, eventId, dismiss, ct);
        if (!result.Success) return BadRequest(result.Error ?? "This feedback reminder is unavailable.");
        TempData["Notice"] = dismiss ? "Reminder dismissed. You can still give feedback from the event page." : "We'll remind you again in 24 hours.";
        return RedirectToPage(new { past = Past, allFeedback = AllFeedback, Search, Place, Category, Person });
    }

    private static string? FilterText(string? value)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) return null;
        return text.Length <= FilterTextLimit ? text : text[..FilterTextLimit];
    }
}
