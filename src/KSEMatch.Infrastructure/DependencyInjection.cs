using KSEMatch.Infrastructure.Authentication;
using KSEMatch.Infrastructure.Configuration;
using KSEMatch.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using KSEMatch.Application.Services;
using KSEMatch.Application.Services.Implementation;
using KSEMatch.Application.Settings;
using KSEMatch.Infrastructure.Persistence;
using System.Security.Cryptography.X509Certificates;
using Npgsql;
using KSEMatch.Application.Analytics;

namespace KSEMatch.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddOptions<GoogleLoginOptions>().BindConfiguration(GoogleLoginOptions.SectionName).ValidateOnStart();
        services.AddSingleton<IValidateOptions<GoogleLoginOptions>, GoogleLoginOptionsValidator>();
        services.AddSingleton<IConfigureOptions<OpenIdConnectOptions>, ConfigureGoogleOpenIdConnect>();
        services.AddScoped<GoogleAuthenticationEvents>();
        services.AddOptions<SlackLoginOptions>().BindConfiguration("Authentication:Slack");
        services.AddSingleton<IConfigureOptions<OpenIdConnectOptions>, ConfigureSlackOpenIdConnect>();
        services.AddScoped<SlackAuthenticationEvents>();
        services.AddScoped<SessionCookieEvents>();
        var connection = configuration.GetConnectionString("KSEMatch") ?? "";
        var database = new DatabaseSettings { ConnectionString = connection };
        services.AddSingleton(Options.Create(database));
        services.AddSingleton<TimeProvider>(TimeProvider.System);
        services.AddOptions<EventFlowSettings>().BindConfiguration("EventFlow")
            .Validate(o => string.IsNullOrWhiteSpace(o.SlackWorkspaceUrl) || o.SlackConfigured,
                "EventFlow:SlackWorkspaceUrl must be the HTTPS KSE workspace origin, not an app.slack.com/client link.")
            .Validate(o => string.IsNullOrWhiteSpace(o.SlackWorkspaceId) || EventFlowSettings.ValidWorkspaceId(o.SlackWorkspaceId),
                "EventFlow:SlackWorkspaceId must be the KSE Slack workspace ID starting with T, not a URL or member ID.")
            .ValidateOnStart();
        services.AddScoped(sp => sp.GetRequiredService<IOptions<EventFlowSettings>>().Value);
        services.AddScoped(sp => new ProfileService(sp.GetRequiredService<IEventFlowStore>(),
            sp.GetRequiredService<EventFlowSettings>(), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped(sp => new EventFlowService(sp.GetRequiredService<IEventFlowStore>(),
            sp.GetRequiredService<EventFlowSettings>(), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped(sp => new CheckInService(sp.GetRequiredService<IEventFlowStore>(), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<IEventFlowService>(sp => new AnalyticsEventFlowService(sp.GetRequiredService<EventFlowService>(),
            sp.GetRequiredService<IProductAnalytics>(), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<IProfileService>(sp => new AnalyticsProfileService(sp.GetRequiredService<ProfileService>(),
            sp.GetRequiredService<IProductAnalytics>(), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<ICheckInService>(sp => new AnalyticsCheckInService(sp.GetRequiredService<CheckInService>(),
            sp.GetRequiredService<IProductAnalytics>(), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped(sp => new FeedbackService(sp.GetRequiredService<IEventFlowStore>(), sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IPosterProcessor, KSEMatch.Infrastructure.Images.PosterProcessor>();
        services.AddScoped<ICommunityPostStore>(sp => new PostgresCommunityPostStore(sp.GetRequiredService<KseMatchDbContext>()));
        services.AddScoped(sp => new CommunityPostService(sp.GetRequiredService<IEventFlowStore>(), sp.GetRequiredService<ICommunityPostStore>(),
            sp.GetRequiredService<IPosterProcessor>(), sp.GetRequiredService<EventFlowSettings>(), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<ICommunityPostService>(sp => new AnalyticsCommunityPostService(sp.GetRequiredService<CommunityPostService>(),
            sp.GetRequiredService<IProductAnalytics>(), sp.GetRequiredService<TimeProvider>()));
        services.AddScoped<IFeedbackService>(sp => new AnalyticsFeedbackService(sp.GetRequiredService<FeedbackService>(),
            sp.GetRequiredService<IProductAnalytics>(), sp.GetRequiredService<TimeProvider>()));
        if (database.IsConfigured) services.AddHostedService<KeyRingValidationService>();
        var protection = services.AddDataProtection().SetApplicationName("KSEMatch:" + environment.EnvironmentName);
        if (database.IsConfigured)
        {
            var parsed = new NpgsqlConnectionStringBuilder(connection);
            if (parsed.SslMode != SslMode.VerifyFull)
                throw new InvalidOperationException("The application database connection must use SSL Mode=VerifyFull.");
            // Neon uses validated TLS/password login. Avoid probing unavailable Kerberos libraries in Linux images.
            parsed.GssEncryptionMode = GssEncryptionMode.Disable;
            database.ConnectionString = parsed.ConnectionString;
            var encoded = configuration["DataProtection:CertificatePemBase64"];
            var privateKey = configuration["DataProtection:PrivateKeyPemBase64"];
            if (string.IsNullOrWhiteSpace(encoded) || string.IsNullOrWhiteSpace(privateKey))
                throw new InvalidOperationException("Set DataProtection:CertificatePemBase64 and DataProtection:PrivateKeyPemBase64 before enabling database-backed sessions.");
            X509Certificate2 certificate;
            try
            {
                certificate = X509Certificate2.CreateFromEncryptedPem(
                    System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(encoded)),
                    System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(privateKey)),
                    configuration["DataProtection:CertificatePassword"] ?? "");
                if (!certificate.HasPrivateKey || certificate.NotAfter.ToUniversalTime() <= DateTime.UtcNow ||
                    certificate.NotBefore.ToUniversalTime() > DateTime.UtcNow || certificate.GetRSAPublicKey() is null)
                    throw new InvalidOperationException();
            }
            catch (Exception ex) when (ex is FormatException or System.Security.Cryptography.CryptographicException or InvalidOperationException)
            {
                throw new InvalidOperationException("The Data Protection certificate is invalid, expired, or lacks its private key.");
            }
            services.AddSingleton(certificate);
            services.AddDbContextFactory<KseMatchDbContext>(options => options.UseNpgsql(parsed.ConnectionString));
            services.AddScoped<IEventFlowStore, PostgresEventFlowStore>();
            protection.ProtectKeysWithCertificate(certificate);
            services.AddOptions<Microsoft.AspNetCore.DataProtection.KeyManagement.KeyManagementOptions>()
                .Configure<IDbContextFactory<KseMatchDbContext>>((options, factory) =>
                    options.XmlRepository = new DatabaseKeyRepository(factory));
        }
        else protection.AddKeyManagementOptions(options => options.XmlRepository = new ProcessKeyRepository());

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
        }).AddOpenIdConnect(AuthenticationDefaults.GoogleScheme, _ => { })
            .AddOpenIdConnect(AuthenticationDefaults.SlackScheme, _ => { });

        services.AddAuthorization();
        return services;
    }
}
