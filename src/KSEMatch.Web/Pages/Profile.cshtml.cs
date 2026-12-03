using KSEMatch.Application.Services;
using KSEMatch.Application.Settings;
using Microsoft.AspNetCore.Mvc;

namespace KSEMatch.Web.Pages;

public sealed class ProfileModel : EventPageModel
{
    [BindProperty] public string DisplayName { get; set; } = "";
    [BindProperty] public string SlackMemberId { get; set; } = "";
    [BindProperty] public bool Publish { get; set; }
    [BindProperty(SupportsGet = true)] public bool ForPosting { get; set; }
    public string? SlackUrl => HttpContext.RequestServices.GetRequiredService<EventFlowSettings>().ProfileUrl(SlackMemberId);
    public string? Error { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var user = await Store.GetUserAsync(ActorId, ct);
        if (user is null) return Challenge();
        DisplayName = user.DisplayName; SlackMemberId = user.SlackMemberId; Publish = user.IsPublished;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        if (!ModelState.IsValid) { Error = "Please complete the profile fields."; return Page(); }
        var result = await HttpContext.RequestServices.GetRequiredService<IProfileService>()
            .SaveAsync(ActorId, new(DisplayName, SlackMemberId, Publish), ct);
        if (!result.Success) { Error = result.Error; return Page(); }
        TempData["Notice"] = Publish ? "Profile saved. You can now join an event's interested list." : "Profile hidden and event interests withdrawn.";
        if (ForPosting && Publish) return Redirect("/events/new");
        return RedirectToPage("/Events/Index");
    }
}
