using KSEMatch.Application.Services;
using KSEMatch.Application.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using KSEMatch.Infrastructure.Authentication;
using KSEMatch.Infrastructure.Configuration;

namespace KSEMatch.Web.Pages;

public sealed class ProfileModel : EventPageModel
{
    [BindProperty] public string DisplayName { get; set; } = "";
    private string SlackMemberId { get; set; } = "";
    [BindProperty] public bool Publish { get; set; }
    [BindProperty(SupportsGet = true)] public bool ForPosting { get; set; }
    public string? SlackUrl => HttpContext.RequestServices.GetRequiredService<EventFlowSettings>().ProfileUrl(SlackMemberId);
    public string? Error { get; private set; }
    public bool SlackConnected { get; private set; }
    public bool InterestEmailsOn { get; private set; }
    public bool CanEnableInterestEmails => HttpContext.RequestServices.GetRequiredService<IOptions<InterestEmailOptions>>().Value.Enabled &&
        User.Identity?.AuthenticationType == AuthenticationDefaults.GoogleScheme &&
        InterestEmailOptions.IsEmailAddress(User.FindFirstValue("email"));
    public bool CanConnectSlack => HttpContext.RequestServices.GetRequiredService<IOptions<SlackLoginOptions>>().Value.IsConfigured &&
        HttpContext.RequestServices.GetRequiredService<EventFlowSettings>() is { SlackConfigured: true } settings &&
        EventFlowSettings.ValidWorkspaceId(settings.SlackWorkspaceId);
    public string? SlackNotice => Request.Query["slack"].ToString() switch
    {
        "connected" => "Slack connected. Save your profile when you’re ready to publish your contact.",
        "ineligible" => "Use your verified KSE email in the KSE Slack workspace.",
        "link-failed" => "Slack could not be linked. Check that it uses the same KSE email and is not already connected to another KSEMatch account.",
        _ => null
    };

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var user = await Store.GetUserAsync(ActorId, ct);
        if (user is null) return Challenge();
        SlackConnected = user.VerifiedSlackMemberId is not null;
        InterestEmailsOn = user.InterestNotificationEmail is not null;
        DisplayName = user.DisplayName; SlackMemberId = user.SlackMemberId; Publish = user.IsPublished;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var user = await Store.GetUserAsync(ActorId, ct);
        if (user is null) return Challenge();
        SlackConnected = user.VerifiedSlackMemberId is not null;
        InterestEmailsOn = user.InterestNotificationEmail is not null;
        SlackMemberId = user.SlackMemberId;
        if (!ModelState.IsValid) { Error = "Please complete the profile fields."; return Page(); }
        var result = await HttpContext.RequestServices.GetRequiredService<IProfileService>()
            .SaveAsync(ActorId, DisplayName, Publish, ct);
        if (!result.Success) { Error = result.Error; return Page(); }
        TempData["Notice"] = Publish ? "Profile saved. You can now join an event's interested list." : "Profile hidden and event interests withdrawn.";
        if (ForPosting && Publish) return Redirect("/events/new");
        return RedirectToPage("/Events/Index");
    }

    public IActionResult OnPostConnectSlack()
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        if (!CanConnectSlack) return RedirectToPage();
        var properties = new AuthenticationProperties { RedirectUri = ForPosting ? "/profile?forPosting=true" : "/profile" };
        properties.Items[SlackAuthenticationEvents.LinkUserItem] = User.FindFirstValue(AuthenticationDefaults.UserIdClaim);
        return Challenge(properties, AuthenticationDefaults.SlackScheme);
    }

    public async Task<IActionResult> OnPostInterestEmailAsync(bool receiveInterestEmail, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        if (receiveInterestEmail && !CanEnableInterestEmails) return BadRequest();
        await Store.SetInterestNotificationEmailAsync(ActorId,
            receiveInterestEmail ? User.FindFirstValue("email") : null, ct);
        TempData["InterestEmailNotice"] = receiveInterestEmail ? "Event interest emails are on." : "Event interest emails are off.";
        return RedirectToPage("/Profile", null, null, "interest-emails");
    }
}
