using System.Globalization;
using System.Security.Claims;
using KSEMatch.Application.Services;
using KSEMatch.Application.Settings;
using KSEMatch.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace KSEMatch.Infrastructure.Authentication;

public sealed class SlackAuthenticationEvents(
    EventFlowSettings workspace, IOptions<KseAccessSettings> access,
    IOptions<SlackLoginOptions> settings, IOptions<DatabaseSettings> database, TimeProvider clock) : OpenIdConnectEvents
{
    public const string Issuer = "https://slack.com";
    public const string TeamClaim = "https://slack.com/team_id";
    public const string MemberClaim = "https://slack.com/user_id";
    public const string LinkUserItem = "slack-link-user";
    public const string NewAccountItem = "slack-new-account";

    public override Task RedirectToIdentityProvider(RedirectContext context)
    {
        context.ProtocolMessage.SetParameter("team", workspace.SlackWorkspaceId);
        return Task.CompletedTask;
    }

    public override async Task TicketReceived(TicketReceivedContext context)
    {
        var principal = context.Principal!;
        var linking = context.Properties!.Items.TryGetValue(LinkUserItem, out var linkUser);
        var team = principal.FindFirstValue(TeamClaim);
        var member = principal.FindFirstValue(MemberClaim) ?? principal.FindFirstValue("sub");
        var email = principal.FindFirstValue("email");
        var ct = context.HttpContext.RequestAborted;
        if (!settings.Value.IsConfigured || !database.Value.IsConfigured ||
            !EventFlowSettings.ValidWorkspaceId(team) || team != workspace.SlackWorkspaceId ||
            member != principal.FindFirstValue("sub") || workspace.ProfileUrl(member) is null ||
            !bool.TryParse(principal.FindFirstValue("email_verified"), out var verified) || !verified ||
            !HasKseEmail(email, access.Value.AllowedEmailDomain))
        {
            Redirect(context, linking ? "/profile?slack=ineligible" : "/login?slack=ineligible");
            return;
        }

        var store = context.HttpContext.RequestServices.GetRequiredService<IEventFlowStore>();
        if (linking)
        {
            var current = (await context.HttpContext.AuthenticateAsync(AuthenticationDefaults.SessionScheme)).Principal;
            var linked = Guid.TryParse(linkUser, out var id) &&
                current?.FindFirstValue(AuthenticationDefaults.UserIdClaim) == linkUser &&
                string.Equals(current.FindFirstValue("email"), email, StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(current.FindFirstValue(AuthenticationDefaults.SessionVersionClaim), out var version) &&
                await store.LinkSlackAsync(id, version, team!, member!, ct);
            var returnPath = context.ReturnUri == "/profile?forPosting=true" ? context.ReturnUri + "&" : "/profile?";
            Redirect(context, returnPath + "slack=" + (linked ? "connected" : "link-failed"));
            return;
        }

        var user = context.Properties.Items.ContainsKey(NewAccountItem)
            ? await store.GetOrCreateSlackUserAsync(team!, member!, clock.GetUtcNow(), ct)
            : await store.GetSlackUserAsync(team!, member!, ct);
        if (user is null || user.IsDisabled)
        {
            Redirect(context, user is null ? "/login?slack=unlinked" : "/login?slack=failed");
            return;
        }

        context.Principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("email", email!), new Claim("sub", member!), new Claim(TeamClaim, team!),
            new Claim(AuthenticationDefaults.UserIdClaim, user.Id.ToString()),
            new Claim(AuthenticationDefaults.SessionVersionClaim, user.SessionVersion.ToString(CultureInfo.InvariantCulture))
        ], AuthenticationDefaults.SlackScheme, "email", "role"));
        context.ReturnUri = user.IsPublished ? "/account" : "/profile";
    }

    internal static bool HasKseEmail(string? email, string domain) =>
        email is not null && email.Count(c => c == '@') == 1 && !email.Any(char.IsWhiteSpace) &&
        email.IndexOf('@') > 0 && email.EndsWith("@" + domain, StringComparison.OrdinalIgnoreCase);

    public override Task RemoteFailure(RemoteFailureContext context)
    {
        context.HandleResponse();
        context.Response.Redirect(context.Properties?.Items.ContainsKey(LinkUserItem) == true
            ? "/profile?slack=link-failed" : "/login?slack=failed");
        return Task.CompletedTask;
    }

    private static void Redirect(TicketReceivedContext context, string path)
    {
        context.HandleResponse();
        context.Response.Redirect(path);
    }
}
