using KSEMatch.Application.Services;
using KSEMatch.Application.Services.Implementation;
using KSEMatch.Application.Settings;
using KSEMatch.Infrastructure.Configuration;
using KSEMatch.Web.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Http.Features;
using KSEMatch.Infrastructure.Authentication;
using KSEMatch.Web.Middleware;
using System.Security.Claims;
using System.Threading.RateLimiting;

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
        services.AddOptions<InterestEmailOptions>().BindConfiguration("Email")
            .Validate(options => !options.Enabled || (!string.IsNullOrWhiteSpace(options.BrevoApiKey) &&
                InterestEmailOptions.IsEmailAddress(options.FromAddress) && !string.IsNullOrWhiteSpace(options.FromName)),
                "Set Email:BrevoApiKey, Email:FromAddress, and Email:FromName before enabling interest email.")
            .ValidateOnStart();
        services.AddHttpClient("BrevoInterestEmail", client => client.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        services.AddHostedService(sp => new KSEMatch.Infrastructure.Notifications.InterestEmailSender(
            sp.GetRequiredService<IServiceScopeFactory>(), sp.GetRequiredService<IHttpClientFactory>(),
            sp.GetRequiredService<IOptions<InterestEmailOptions>>(), new Uri(sp.GetRequiredService<IOptions<SiteOptions>>().Value.PublicOrigin),
            sp.GetRequiredService<TimeProvider>(), sp.GetRequiredService<ILogger<KSEMatch.Infrastructure.Notifications.InterestEmailSender>>()));
        services.AddScoped<KSEMatch.Web.Filters.ProductAnalyticsPageFilter>();
        services.AddRazorPages(options =>
        {
            options.Conventions.ConfigureFilter(new Microsoft.AspNetCore.Mvc.ServiceFilterAttribute(typeof(KSEMatch.Web.Filters.ProductAnalyticsPageFilter)));
            options.Conventions.AddPageRoute("/Events/Edit", "/events/new");
        });
        services.Configure<FormOptions>(options =>
        {
            options.ValueCountLimit = 24;
            options.KeyLengthLimit = 128;
            // URL-encoded Unicode uses multiple bytes/escapes per character.
            // Accept the advertised 1000-character feedback limit before binding;
            // service character limits and the 32 KiB total request cap still apply.
            options.ValueLengthLimit = 16 * 1024;
            options.MultipartBodyLengthLimit = RequestProtectionOptions.MaximumUploadBodyBytes;
        });
        services.AddOptions<RequestProtectionOptions>().BindConfiguration("RequestProtection")
            .Validate(o => o.ConcurrentRequests is > 0 and <= 100 && o.TotalRequestsPerMinute > 0 &&
                o.SignInStartsPerMinute > 0 && o.ReadsPerUserPerMinute > 0 && o.WritesPerUserPerMinute > 0,
                "Request protection limits must be positive and concurrency must not exceed 100.").ValidateOnStart();
        services.AddSingleton<RequestAdmissionLimits>();
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                if (context.User.Identity?.IsAuthenticated != true || RequestAdmissionLimits.IsErrorReexecution(context))
                    return RateLimitPartition.GetNoLimiter("anonymous-or-error");
                var user = context.User.FindFirstValue(AuthenticationDefaults.UserIdClaim) ?? context.User.FindFirstValue("sub") ?? "unknown";
                var write = !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method);
                var limits = context.RequestServices.GetRequiredService<IOptions<RequestProtectionOptions>>().Value;
                return RateLimitPartition.GetFixedWindowLimiter(user + (write ? ":write" : ":read"), _ => new()
                {
                    PermitLimit = write ? limits.WritesPerUserPerMinute : limits.ReadsPerUserPerMinute,
                    Window = TimeSpan.FromMinutes(1), QueueLimit = 0, AutoReplenishment = true
                });
            });
            options.OnRejected = (rejected, _) => new ValueTask(RequestAdmissionLimits.RejectAsync(rejected.HttpContext, rejected.Lease));
        });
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
