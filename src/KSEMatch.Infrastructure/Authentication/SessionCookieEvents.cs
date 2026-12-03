using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;
using KSEMatch.Infrastructure.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;
using KSEMatch.Application.Analytics;

namespace KSEMatch.Infrastructure.Authentication;

public sealed class SessionCookieEvents(IAccountAccessService access) : CookieAuthenticationEvents
{
    public override Task SignedIn(CookieSignedInContext context)
    {
        if (Guid.TryParse(context.Principal?.FindFirstValue(AuthenticationDefaults.UserIdClaim), out var actorId))
        {
            var services = context.HttpContext.RequestServices;
            services.GetRequiredService<IProductAnalytics>().TryCapture(new(ProductEvent.LoginSucceeded, actorId,
                services.GetRequiredService<TimeProvider>().GetUtcNow()));
        }
        return Task.CompletedTask;
    }

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var rejected = access.Evaluate(GoogleIdentityMapper.Map(context.Principal)) != AccountAccessResult.Allowed;
        var provider = context.HttpContext.RequestServices;
        if (!rejected && provider.GetRequiredService<IOptions<DatabaseSettings>>().Value.IsConfigured)
        {
            var user = Guid.TryParse(context.Principal?.FindFirstValue(AuthenticationDefaults.UserIdClaim), out var id)
                ? await provider.GetRequiredService<IEventFlowStore>().GetUserAsync(id, context.HttpContext.RequestAborted) : null;
            rejected = user is null || user.IsDisabled || !int.TryParse(
                context.Principal?.FindFirstValue(AuthenticationDefaults.SessionVersionClaim), out var version) || version != user.SessionVersion;
        }
        if (rejected)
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
