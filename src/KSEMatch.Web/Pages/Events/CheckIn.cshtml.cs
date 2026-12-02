using KSEMatch.Application.Models;
using KSEMatch.Application.Services.Implementation;
using Microsoft.AspNetCore.Mvc;

namespace KSEMatch.Web.Pages.Events;

public sealed class CheckInModel : EventPageModel
{
    public CommunityEvent Event { get; private set; } = null!;
    public bool Ended => Event.EndsAt <= Clock.GetUtcNow();
    [BindProperty] public bool? Contacted { get; set; }
    [BindProperty] public DateOnly? FirstContactDate { get; set; }
    [BindProperty] public bool? Agreed { get; set; }
    [BindProperty] public bool? AttendedTogether { get; set; }
    [BindProperty] public bool? Helped { get; set; }
    public string? Error { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        if (await LoadAsync(id, ct) is { } unavailable) return unavailable;
        if (await Store.GetCheckInAsync(ActorId, id, ct) is { } saved)
        { Contacted = saved.Contacted; FirstContactDate = saved.FirstContactDate; Agreed = saved.Agreed; AttendedTogether = saved.AttendedTogether; Helped = saved.Helped; }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id, CancellationToken ct)
    {
        if (await LoadAsync(id, ct) is { } unavailable) return unavailable;
        if (!ModelState.IsValid) { Error = "Please check your answers and date."; return Page(); }
        var result = await HttpContext.RequestServices.GetRequiredService<CheckInService>().SaveAsync(ActorId, id,
            new(Contacted, FirstContactDate, Agreed, AttendedTogether, Helped), ct);
        if (!result.Success) { Error = result.Error; return Page(); }
        TempData["Notice"] = "Your check-in was saved. Thank you! You can update it later.";
        return RedirectToPage("/Events/Index", new { past = Ended });
    }

    private async Task<IActionResult?> LoadAsync(Guid id, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var item = await Store.GetEventAsync(id, ct);
        if (item is null || !item.IsPublished || !await Store.HasInterestAsync(ActorId, id, false, ct)) return NotFound();
        Event = item; return null;
    }
}
