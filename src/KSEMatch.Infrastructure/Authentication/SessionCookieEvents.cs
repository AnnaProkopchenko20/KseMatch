using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace KSEMatch.Infrastructure.Authentication;

public sealed class SessionCookieEvents(IAccountAccessService access) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        if (access.Evaluate(GoogleIdentityMapper.Map(context.Principal)) != AccountAccessResult.Allowed)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(AuthenticationDefaults.SessionScheme);
        }
    }

    public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
    {
        context.Response.Redirect("/login"); // No user-supplied return URL.
        return Task.CompletedTask;
    }
}
