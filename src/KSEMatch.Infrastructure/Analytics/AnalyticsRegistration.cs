using KSEMatch.Application.Analytics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PostHog;
using PostHog.Config;
using Microsoft.Extensions.Logging;

namespace KSEMatch.Infrastructure.Analytics;

public static class AnalyticsRegistration
{
    public static void AddProductAnalytics(this IHostApplicationBuilder builder)
        => builder.Services.AddProductAnalytics(builder.Configuration);

    public static void AddProductAnalytics(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<AnalyticsSettings>().BindConfiguration("Analytics");
        services.AddScoped<AnalyticsRequestState>();
        if (!configuration.GetValue<bool>("Analytics:Enabled"))
        {
            services.AddSingleton<IProductAnalytics, NullProductAnalytics>();
            return;
        }

        services.AddOptions<PostHogOptions>().BindConfiguration("PostHog")
            .Validate(o => !string.IsNullOrWhiteSpace(o.ProjectToken) &&
                !o.ProjectToken.StartsWith("phx_", StringComparison.Ordinal) &&
                !o.ProjectToken.StartsWith("phs_", StringComparison.Ordinal), "Set PostHog:ProjectToken to the project ingestion token.")
            .Validate(o => o.HostUrl is { Scheme: "https" } &&
                (o.HostUrl.AbsoluteUri == "https://eu.i.posthog.com/" || o.HostUrl.AbsoluteUri == "https://us.i.posthog.com/"),
                "Set PostHog:HostUrl to the EU or US HTTPS ingestion origin.")
            .ValidateOnStart();
        // Our bounded diagnostics contain no exception or payload. Do not allow
        // SDK debug/error logging to accidentally include a capture payload.
        services.AddLogging(logging => logging.AddFilter("PostHog", LogLevel.None));
        services.AddPostHog(config => config.PostConfigure(options =>
        {
            // This project needs only explicit product events. Do not use tracing
            // headers, request enrichment, error capture or feature flag polling.
            options.SecretKey = null;
            options.CaptureUnhandledExceptions = false;
            options.BeforeSend = PostHogProductAnalytics.Scrub;
            options.SuperProperties.Clear();
            options.MaxQueueSize = 1000;
            options.MaxBatchSize = 50;
            options.FlushAt = 10;
            options.FlushInterval = TimeSpan.FromSeconds(5);
            options.MaxRetries = 0; // A finite network budget; local data is authoritative.
        }).ConfigureHttpClient(http => http.ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(2))));
        services.AddSingleton<AnalyticsDiagnostics>();
        services.AddScoped<IProductAnalytics, PostHogProductAnalytics>();
        services.AddSingleton<AnalyticsFlush>();
        services.AddHostedService(sp => sp.GetRequiredService<AnalyticsFlush>());
    }
}
