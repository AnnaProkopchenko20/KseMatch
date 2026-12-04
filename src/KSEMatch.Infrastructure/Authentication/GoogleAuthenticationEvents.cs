using System.Security.Claims;
using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using KSEMatch.Application.Settings;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using KSEMatch.Infrastructure.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KSEMatch.Infrastructure.Authentication;

public sealed class GoogleAuthenticationEvents(
    IAccountAccessService access,
    IOptions<KseAccessSettings> settings) : OpenIdConnectEvents
{
    private const string FailureItem = "LoginFailure";

    public override Task RedirectToIdentityProvider(RedirectContext context)
    {
        // Account-chooser hint only. Application checks the returned signed identity.
        context.ProtocolMessage.SetParameter("hd", settings.Value.AllowedEmailDomain);
        context.ProtocolMessage.Prompt = "select_account";
        return Task.CompletedTask;
    }

    public override async Task TokenValidated(TokenValidatedContext context)
    {
        var decision = access.Evaluate(GoogleIdentityMapper.Map(context.Principal));
        if (decision != AccountAccessResult.Allowed)
        {
            context.HttpContext.Items[FailureItem] = decision switch
            {
                AccountAccessResult.WrongAccount => "wrong-account",
                _ => "invalid-identity"
            };
            context.Fail("Account is not eligible for KSEMatch.");
            return;
        }

        // Keep only the identity information needed for our encrypted session.
        var claims = context.Principal!.Claims.Where(c =>
            c.Type is "sub" or "email" or "email_verified" or "hd").ToList();
        var provider = context.HttpContext.RequestServices;
        if (provider.GetRequiredService<IOptions<DatabaseSettings>>().Value.IsConfigured)
        {
            var store = provider.GetRequiredService<IEventFlowStore>();
            var user = await store.GetOrCreateUserAsync(
                "https://accounts.google.com", context.Principal.FindFirstValue("sub")!,
                provider.GetRequiredService<TimeProvider>().GetUtcNow(), context.HttpContext.RequestAborted);
            if (user.IsDisabled) { context.Fail("Account disabled."); return; }
            if (user.InterestNotificationEmail is { } optedInEmail &&
                !string.Equals(optedInEmail, context.Principal.FindFirstValue("email"), StringComparison.OrdinalIgnoreCase))
                await store.SetInterestNotificationEmailAsync(user.Id, null, context.HttpContext.RequestAborted);
            claims.Add(new Claim(AuthenticationDefaults.UserIdClaim, user.Id.ToString()));
            claims.Add(new Claim(AuthenticationDefaults.SessionVersionClaim, user.SessionVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
        context.Principal = new ClaimsPrincipal(new ClaimsIdentity(
            claims, AuthenticationDefaults.GoogleScheme, "email", "role"));
    }

    public override Task RemoteFailure(RemoteFailureContext context)
    {
        var reason = context.HttpContext.Items[FailureItem] as string ?? "failed";
        context.HandleResponse();
        context.Response.Redirect("/login-error?reason=" + reason);
        return Task.CompletedTask;
    }

    public override Task AccessDenied(AccessDeniedContext context)
    {
        context.HandleResponse();
        context.Response.Redirect("/login-error?reason=cancelled");
        return Task.CompletedTask;
    }
}
