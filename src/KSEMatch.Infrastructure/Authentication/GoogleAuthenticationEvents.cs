using System.Security.Claims;
using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using KSEMatch.Application.Settings;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;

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

    public override Task TokenValidated(TokenValidatedContext context)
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
            return Task.CompletedTask;
        }

        // Keep only the identity information needed for our encrypted session.
        var claims = context.Principal!.Claims.Where(c =>
            c.Type is "sub" or "email" or "email_verified" or "hd");
        context.Principal = new ClaimsPrincipal(new ClaimsIdentity(
            claims, AuthenticationDefaults.GoogleScheme, "email", "role"));
        return Task.CompletedTask;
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
