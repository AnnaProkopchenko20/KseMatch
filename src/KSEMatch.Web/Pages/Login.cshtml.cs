using KSEMatch.Infrastructure.Authentication;
using KSEMatch.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using KSEMatch.Application.Settings;

namespace KSEMatch.Web.Pages;

public sealed class LoginModel(IOptions<GoogleLoginOptions> google, IOptions<SlackLoginOptions> slack,
    IOptions<DatabaseSettings> database, IOptions<EventFlowSettings> workspace, TimeProvider clock) : PageModel
{
    [BindProperty] public bool RememberDevice { get; set; }
    public bool LoginAvailable => google.Value.IsConfigured;
    public bool SlackAvailable => slack.Value.IsConfigured && database.Value.IsConfigured &&
        workspace.Value.SlackConfigured && EventFlowSettings.ValidWorkspaceId(workspace.Value.SlackWorkspaceId);
    public string? SlackNotice => Request.Query["slack"].ToString() switch
    {
        "ineligible" => "Use your verified KSE email in the KSE Slack workspace.",
        "unlinked" => "If you already use KSEMatch, sign in with Google and choose Connect Slack in My profile. New to KSEMatch? Choose Create an account with Slack.",
        "failed" => "Slack sign-in could not be completed. Try again or use Google.",
        _ => null
    };
    public IActionResult OnGet() => User.Identity?.IsAuthenticated == true ? RedirectToPage("/Account") : Page();

    public IActionResult OnPostGoogle()
    {
        if (!LoginAvailable)
            return RedirectToPage("/LoginError", new { reason = "unavailable" });
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToPage("/Account");
        return Challenge(SessionProperties(), AuthenticationDefaults.GoogleScheme);
    }

    public IActionResult OnPostSlack(bool newAccount)
    {
        if (!SlackAvailable) return RedirectToPage("/LoginError", new { reason = "unavailable" });
        if (User.Identity?.IsAuthenticated == true) return RedirectToPage("/Account");
        var properties = SessionProperties();
        if (newAccount) properties.Items[SlackAuthenticationEvents.NewAccountItem] = "true";
        return Challenge(properties, AuthenticationDefaults.SlackScheme);
    }

    private AuthenticationProperties SessionProperties() => new()
        {
            RedirectUri = "/account",
            IsPersistent = RememberDevice,
            AllowRefresh = false,
            ExpiresUtc = clock.GetUtcNow().Add(RememberDevice ? AuthenticationDefaults.RememberedLifetime : AuthenticationDefaults.SessionLifetime)
        };
}
