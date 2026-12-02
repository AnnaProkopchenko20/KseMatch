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

namespace KSEMatch.Web.IntegrationTests;

// Only the test assembly contains a simulated identity provider. The real app
// has no fake-account picker, bypass endpoint, or alternative token authority.
public sealed class LoginWebFactory : WebApplicationFactory<Program>
{
    private readonly RSA rsa = RSA.Create(2048);
    private readonly RSA wrongRsa = RSA.Create(2048);
    public readonly TestClock Clock = new();
    public string Email { get; set; } = "tester@kse.org.ua";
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
    public Dictionary<string, string?> ConfigurationOverrides { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Site:PublicOrigin"] = "https://localhost:7147",
            ["Site:ContactEmail"] = "team@kse.org.ua",
            ["Authentication:Google:ClientId"] = Configured ? "test-client" : "",
            ["Authentication:Google:ClientSecret"] = Configured ? "test-secret" : ""
        }).AddInMemoryCollection(ConfigurationOverrides));
        builder.ConfigureTestServices(services =>
        {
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
            new("sub", "google-subject-1"), new("email", Email),
            new("hd", HostedDomain), new("nonce", WrongNonce ? "attacker-nonce" : Nonce)
        };
        if (!OmitEmailVerification)
            claims.Add(EmailVerificationOverride is null
                ? new Claim("email_verified", Verified ? "true" : "false", ClaimValueTypes.Boolean)
                : new Claim("email_verified", EmailVerificationOverride));
        return new ClaimsIdentity(claims);
    }

    private sealed class TokenEndpointHandler(LoginWebFactory owner) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri?.AbsoluteUri != "https://oauth2.googleapis.com/token")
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
