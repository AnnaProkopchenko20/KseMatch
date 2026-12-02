using KSEMatch.Infrastructure.Authentication;
using KSEMatch.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace KSEMatch.Web.Pages;

public sealed class LoginModel(IOptions<GoogleLoginOptions> google) : PageModel
{
    public bool LoginAvailable => google.Value.IsConfigured;
    public IActionResult OnGet() => User.Identity?.IsAuthenticated == true ? RedirectToPage("/Account") : Page();

    public IActionResult OnPostGoogle()
    {
        if (!LoginAvailable)
            return RedirectToPage("/LoginError", new { reason = "unavailable" });
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToPage("/Account");
        return Challenge(new AuthenticationProperties
        {
            RedirectUri = "/account",
            IsPersistent = false,
            AllowRefresh = false,
            ExpiresUtc = DateTimeOffset.UtcNow.Add(AuthenticationDefaults.SessionLifetime)
        }, AuthenticationDefaults.GoogleScheme);
    }
}
