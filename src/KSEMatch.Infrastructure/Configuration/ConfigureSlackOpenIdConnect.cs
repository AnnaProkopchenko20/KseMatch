using KSEMatch.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace KSEMatch.Infrastructure.Configuration;

public sealed class ConfigureSlackOpenIdConnect(IOptions<SlackLoginOptions> slack)
    : IConfigureNamedOptions<OpenIdConnectOptions>
{
    public void Configure(OpenIdConnectOptions options) => Configure(Options.DefaultName, options);

    public void Configure(string? name, OpenIdConnectOptions options)
    {
        if (name != AuthenticationDefaults.SlackScheme) return;
        options.Authority = SlackAuthenticationEvents.Issuer;
        options.ClientId = slack.Value.IsConfigured ? slack.Value.ClientId : "not-configured";
        options.ClientSecret = slack.Value.IsConfigured ? slack.Value.ClientSecret : "not-configured";
        options.SignInScheme = AuthenticationDefaults.SessionScheme;
        options.CallbackPath = "/signin-slack";
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.ResponseMode = OpenIdConnectResponseMode.Query;
        options.UsePkce = false; // Slack's discovery document does not advertise PKCE.
        options.PushedAuthorizationBehavior = PushedAuthorizationBehavior.Disable;
        options.MapInboundClaims = false;
        options.SaveTokens = false;
        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("email");
        options.TokenValidationParameters.ValidAlgorithms = [SecurityAlgorithms.RsaSha256];
        options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
        options.ProtocolValidator.RequireNonce = true;
        options.EventsType = typeof(SlackAuthenticationEvents);
    }
}
