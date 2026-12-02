using KSEMatch.Application.Services;
using KSEMatch.Application.Services.Implementation;
using KSEMatch.Application.Settings;
using KSEMatch.Infrastructure.Configuration;
using KSEMatch.Web.Configuration;
using Microsoft.Extensions.Options;

namespace KSEMatch.Web.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Keep the established configuration keys while separating business
        // eligibility settings from the provider's client credentials.
        services.AddOptions<KseAccessSettings>().BindConfiguration(GoogleLoginOptions.SectionName);
        services.AddSingleton<IAccountAccessService>(provider => new KseAccountAccessService(
            provider.GetRequiredService<IOptions<KseAccessSettings>>().Value));
        return services;
    }

    public static IServiceCollection AddWebPresentation(this IServiceCollection services)
    {
        services.AddOptions<SiteOptions>().BindConfiguration("Site")
            .PostConfigure<IConfiguration, IHostEnvironment>((site, configuration, environment) =>
            {
                if (string.IsNullOrWhiteSpace(site.PublicOrigin) &&
                    string.Equals(configuration["RENDER"], "true", StringComparison.OrdinalIgnoreCase))
                    site.PublicOrigin = configuration["RENDER_EXTERNAL_URL"] ?? "";
                if (string.IsNullOrWhiteSpace(site.PublicOrigin) && environment.IsDevelopment())
                    site.PublicOrigin = "https://localhost:7147";
            }).ValidateOnStart();
        services.AddSingleton<IValidateOptions<SiteOptions>, SiteOptionsValidator>();
        services.AddRazorPages();
        services.AddAntiforgery(options =>
        {
            options.Cookie.Name = "__Host-KSEMatch.Antiforgery";
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });
        return services;
    }
}
