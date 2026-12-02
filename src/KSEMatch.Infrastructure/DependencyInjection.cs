using KSEMatch.Infrastructure.Authentication;
using KSEMatch.Infrastructure.Configuration;
using KSEMatch.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace KSEMatch.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddOptions<GoogleLoginOptions>().BindConfiguration(GoogleLoginOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<GoogleLoginOptions>, GoogleLoginOptionsValidator>();
        services.AddSingleton<IConfigureOptions<OpenIdConnectOptions>, ConfigureGoogleOpenIdConnect>();
        services.AddScoped<GoogleAuthenticationEvents>();
        services.AddScoped<SessionCookieEvents>();
        services.AddDataProtection().AddKeyManagementOptions(options => options.XmlRepository = new ProcessKeyRepository());

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = AuthenticationDefaults.SessionScheme;
            options.DefaultSignInScheme = AuthenticationDefaults.SessionScheme;
            options.DefaultChallengeScheme = AuthenticationDefaults.SessionScheme;
        }).AddCookie(AuthenticationDefaults.SessionScheme, options =>
        {
            options.Cookie.Name = "__Host-KSEMatch.Session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.Path = "/";
            options.LoginPath = "/login";
            options.AccessDeniedPath = "/login-error";
            options.ExpireTimeSpan = AuthenticationDefaults.SessionLifetime;
            options.SlidingExpiration = false;
            options.EventsType = typeof(SessionCookieEvents);
        }).AddOpenIdConnect(AuthenticationDefaults.GoogleScheme, _ => { });

        services.AddAuthorization();
        return services;
    }
}
