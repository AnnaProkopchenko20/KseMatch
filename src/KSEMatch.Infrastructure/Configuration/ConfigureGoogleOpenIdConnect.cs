using KSEMatch.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace KSEMatch.Infrastructure.Configuration;

public sealed class ConfigureGoogleOpenIdConnect(IOptions<GoogleLoginOptions> google)
    : IConfigureNamedOptions<OpenIdConnectOptions>
{
    public void Configure(OpenIdConnectOptions options) => Configure(Options.DefaultName, options);

    public void Configure(string? name, OpenIdConnectOptions options)
    {
        if (name != AuthenticationDefaults.GoogleScheme) return;
        var settings = google.Value;
        options.Authority = "https://accounts.google.com";
        // Public pages work before setup. The login page never starts an
        // authentication challenge until both real credentials are configured.
        options.ClientId = settings.IsConfigured ? settings.ClientId : "not-configured";
        options.ClientSecret = settings.IsConfigured ? settings.ClientSecret : "not-configured";
        options.SignInScheme = AuthenticationDefaults.SessionScheme;
        options.CallbackPath = "/signin-google";
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.ResponseMode = OpenIdConnectResponseMode.Query;
        options.UsePkce = true;
        options.RequireHttpsMetadata = true;
        options.MapInboundClaims = false;
        options.SaveTokens = false;
        options.UseTokenLifetime = false;
        options.GetClaimsFromUserInfoEndpoint = false;
        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("email");
        options.TokenValidationParameters.ValidateIssuer = true;
        options.TokenValidationParameters.ValidateAudience = true;
        options.TokenValidationParameters.ValidateLifetime = true;
        options.TokenValidationParameters.ClockSkew = TimeSpan.FromSeconds(30);
        options.ProtocolValidator.RequireNonce = true;
        options.EventsType = typeof(GoogleAuthenticationEvents);
    }
}
