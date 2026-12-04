using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;
using KSEMatch.Infrastructure.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;
using KSEMatch.Application.Analytics;
using KSEMatch.Application.Settings;

namespace KSEMatch.Infrastructure.Authentication;

public sealed class SessionCookieEvents(IAccountAccessService access, IOptions<KseAccessSettings> accessSettings,
    IOptions<EventFlowSettings> workspace, IOptions<SlackLoginOptions> slack) : CookieAuthenticationEvents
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
        var principal = context.Principal!;
        var slackSession = principal.Identity?.AuthenticationType == AuthenticationDefaults.SlackScheme;
        var team = principal.FindFirstValue(SlackAuthenticationEvents.TeamClaim);
        var rejected = slackSession
            ? !slack.Value.IsConfigured || team is null || team != workspace.Value.SlackWorkspaceId ||
              !SlackAuthenticationEvents.HasKseEmail(principal.FindFirstValue("email"), accessSettings.Value.AllowedEmailDomain)
            : access.Evaluate(GoogleIdentityMapper.Map(principal)) != AccountAccessResult.Allowed;
        var provider = context.HttpContext.RequestServices;
        if (!rejected && provider.GetRequiredService<IOptions<DatabaseSettings>>().Value.IsConfigured)
        {
            var user = Guid.TryParse(context.Principal?.FindFirstValue(AuthenticationDefaults.UserIdClaim), out var id)
                ? await provider.GetRequiredService<IEventFlowStore>().GetUserAsync(id, context.HttpContext.RequestAborted) : null;
            rejected = user is null || user.IsDisabled || !int.TryParse(
                context.Principal?.FindFirstValue(AuthenticationDefaults.SessionVersionClaim), out var version) || version != user.SessionVersion ||
                (slackSession && (user.SlackTeamId != team || user.VerifiedSlackMemberId != principal.FindFirstValue("sub")));
        }
        else if (slackSession) rejected = true;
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
