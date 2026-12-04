using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KSEMatch.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using KSEMatch.Application.Services;
using KSEMatch.Application.Analytics;
using KSEMatch.Infrastructure.Analytics;
using KSEMatch.Application.Settings;
using KSEMatch.Infrastructure.Configuration;
using KSEMatch.TestSupport;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.Repositories;
using System.Security.Cryptography.X509Certificates;

namespace KSEMatch.Web.IntegrationTests;

// Only the test assembly contains a simulated identity provider. The real app
// has no fake-account picker, bypass endpoint, or alternative token authority.
public sealed class LoginWebFactory : WebApplicationFactory<Program>
{
    private readonly RSA rsa = RSA.Create(2048);
    private readonly RSA wrongRsa = RSA.Create(2048);
    public readonly TestClock Clock = new();
    public string Email { get; set; } = "tester@kse.org.ua";
    public string Subject { get; set; } = "google-subject-1";
    public MemoryEventFlowStore? EventStore { get; set; }
    public IProductAnalytics? Analytics { get; set; }
    public HttpMessageHandler? AnalyticsTransport { get; set; }
    public IXmlRepository? KeyRepository { get; set; }
    public X509Certificate2? KeyCertificate { get; set; }
    public string HostedDomain { get; set; } = "kse.org.ua";
    public bool Verified { get; set; } = true;
    public bool OmitEmailVerification { get; set; }
    public string? EmailVerificationOverride { get; set; }
    public string Nonce { get; set; } = "";
    public string Audience { get; set; } = "test-client";
    public string Issuer { get; set; } = "https://accounts.google.com";
    public bool Expired { get; set; }
    public bool WrongSignature { get; set; }
    public bool WrongNonce { get; set; }
    public bool Configured { get; set; } = true;
    public string? SlackTeam { get; set; }
    public Dictionary<string, string?> ConfigurationOverrides { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Site:PublicOrigin"] = "https://localhost:7147",
            ["Site:ContactEmail"] = "team@kse.org.ua",
            ["Authentication:Google:ClientId"] = Configured ? "test-client" : "",
            ["Authentication:Google:ClientSecret"] = Configured ? "test-secret" : "",
            ["Analytics:Enabled"] = "false"
        }).AddInMemoryCollection(ConfigurationOverrides));
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            if (Analytics is not null) services.AddSingleton<IProductAnalytics>(Analytics);
            if (AnalyticsTransport is not null)
            {
                // Minimal-host test configuration overrides arrive after Program's
                // registration. Apply the same optional registration here using
                // the explicit enabled configuration for the real-SDK HTTP test.
                services.AddProductAnalytics(new ConfigurationBuilder().AddInMemoryCollection(ConfigurationOverrides).Build());
                services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => AnalyticsTransport));
            }
            if (EventStore is not null)
            {
                services.AddSingleton<IOptions<DatabaseSettings>>(Options.Create(new DatabaseSettings { ConnectionString = "test-only" }));
                services.AddSingleton<IEventFlowStore>(EventStore);
                services.AddSingleton<ICommunityPostStore>(EventStore);
                services.Configure<EventFlowSettings>(o => o.SlackWorkspaceUrl = "https://example-kse.slack.com");
            }
            if (KeyRepository is not null)
            {
                services.AddHostedService<KSEMatch.Infrastructure.Security.KeyRingValidationService>();
                services.AddDataProtection().SetApplicationName("KSEMatch:Integration")
                    .ProtectKeysWithCertificate(KeyCertificate!)
                    .AddKeyManagementOptions(o => o.XmlRepository = KeyRepository);
            }
            services.PostConfigure<CookieAuthenticationOptions>(AuthenticationDefaults.SessionScheme, options => options.TimeProvider = Clock);
            services.PostConfigure<OpenIdConnectOptions>(AuthenticationDefaults.GoogleScheme, options =>
            {
                var config = new OpenIdConnectConfiguration
                {
                    Issuer = "https://accounts.google.com",
                    AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth",
                    TokenEndpoint = "https://oauth2.googleapis.com/token"
                };
                config.SigningKeys.Add(new RsaSecurityKey(rsa) { KeyId = "test-key" });
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(config);
                options.Backchannel = new HttpClient(new TokenEndpointHandler(this));
            });
            services.PostConfigure<OpenIdConnectOptions>(AuthenticationDefaults.SlackScheme, options =>
            {
                var config = new OpenIdConnectConfiguration
                {
                    Issuer = SlackAuthenticationEvents.Issuer,
                    AuthorizationEndpoint = "https://slack.com/openid/connect/authorize",
                    TokenEndpoint = "https://slack.com/api/openid.connect.token"
                };
                config.SigningKeys.Add(new RsaSecurityKey(rsa) { KeyId = "test-key" });
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(config);
                options.Backchannel = new HttpClient(new TokenEndpointHandler(this, config.TokenEndpoint));
            });
        });
    }

    public HttpClient Browser() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost:7147"), AllowAutoRedirect = false, HandleCookies = true
    });

    private string Token()
    {
        var key = new RsaSecurityKey(WrongSignature ? wrongRsa : rsa) { KeyId = "test-key" };
        var now = DateTime.UtcNow;
        return new JwtSecurityTokenHandler().CreateEncodedJwt(new SecurityTokenDescriptor
        {
            Issuer = Issuer, Audience = Audience,
            Subject = TokenClaims(),
            NotBefore = now.AddMinutes(-10), IssuedAt = now.AddMinutes(-10),
            Expires = Expired ? now.AddMinutes(-5) : now.AddMinutes(5),
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256)
        });
    }

    private ClaimsIdentity TokenClaims()
    {
        var claims = new List<Claim>
        {
            new("sub", Subject), new("email", Email),
            new("hd", HostedDomain), new("nonce", WrongNonce ? "attacker-nonce" : Nonce)
        };
        if (!OmitEmailVerification)
            claims.Add(EmailVerificationOverride is null
                ? new Claim("email_verified", Verified ? "true" : "false", ClaimValueTypes.Boolean)
                : new Claim("email_verified", EmailVerificationOverride));
        if (SlackTeam is not null)
        {
            claims.Add(new Claim(SlackAuthenticationEvents.TeamClaim, SlackTeam));
            claims.Add(new Claim(SlackAuthenticationEvents.MemberClaim, Subject));
        }
        return new ClaimsIdentity(claims);
    }

    private sealed class TokenEndpointHandler(LoginWebFactory owner, string endpoint = "https://oauth2.googleapis.com/token") : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsoluteUri != endpoint)
                throw new InvalidOperationException("Unexpected backchannel request.");
            var body = JsonSerializer.Serialize(new { id_token = owner.Token(), access_token = "unused-test-token", token_type = "Bearer", expires_in = 300 });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }
}

public sealed class TestClock : TimeProvider
{
    private DateTimeOffset now = DateTimeOffset.UtcNow;
    public override DateTimeOffset GetUtcNow() => now;
    public void Advance(TimeSpan time) => now += time;
}
