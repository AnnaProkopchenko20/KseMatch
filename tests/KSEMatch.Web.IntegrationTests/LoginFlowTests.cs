using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;

namespace KSEMatch.Web.IntegrationTests;

public class LoginFlowTests
{
    internal static async Task<string> AntiforgeryToken(HttpClient client, string page)
    {
        var html = await client.GetStringAsync(page);
        return ReadRequestToken(html);
    }

    internal static string ReadRequestToken(string html)
    {
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "Page must supply a real antiforgery token.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    private static async Task<Uri> StartLogin(LoginWebFactory factory, HttpClient client, string? csrfToken = null, bool remember = false)
    {
        var token = csrfToken ?? await AntiforgeryToken(client, "/login");
        var response = await client.PostAsync("/login?handler=Google", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["__RequestVerificationToken"] = token, ["RememberDevice"] = remember.ToString() }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var url = response.Headers.Location!;
        var query = QueryHelpers.ParseQuery(url.Query);
        factory.Nonce = query["nonce"].ToString();
        return url;
    }

    internal static async Task<HttpResponseMessage> CompleteLogin(LoginWebFactory factory, HttpClient client, string? csrfToken = null, bool remember = false, string? savedSlack = null)
    {
        var url = await StartLogin(factory, client, csrfToken, remember);
        var state = QueryHelpers.ParseQuery(url.Query)["state"].ToString();
        var response = await client.GetAsync(QueryHelpers.AddQueryString("/signin-google", new Dictionary<string, string?>
        { ["code"] = "test-authorization-code", ["state"] = state }));
        if (savedSlack is not null)
            factory.EventStore!.Users.Values.Single(user => user.GoogleSubject == factory.Subject).SlackMemberId = savedSlack;
        return response;
    }

    [Fact]
    public async Task PublicPagesWorkWithoutCredentialsAndProtectedPageStaysPrivate()
    {
        using var factory = new LoginWebFactory { Configured = false };
        using var client = factory.Browser();
        foreach (var page in new[] { "/", "/login", "/privacy", "/login-error", "/css/site.css", "/images/community.jpg", "/healthz" })
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(page)).StatusCode);
        var account = await client.GetAsync("/account");
        Assert.Equal(HttpStatusCode.Redirect, account.StatusCode);
        Assert.Equal("/login", account.Headers.Location!.OriginalString);
        Assert.DoesNotContain("tester@", await account.Content.ReadAsStringAsync());
        var login = await client.GetStringAsync("/login");
        Assert.Contains("Sign-in is not available yet", login);
        Assert.DoesNotContain("google-button", login);
    }

    [Fact]
    public async Task ChallengeUsesGoogleCodePkceAndMinimalScopes()
    {
        using var factory = new LoginWebFactory(); using var client = factory.Browser();
        var url = await StartLogin(factory, client);
        var query = QueryHelpers.ParseQuery(url.Query);
        Assert.Equal("accounts.google.com", url.Host);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.False(string.IsNullOrEmpty(query["code_challenge"]));
        Assert.Equal("openid email", query["scope"]);
        Assert.Equal("https://localhost:7147/signin-google", query["redirect_uri"]);
        Assert.Equal("kse.org.ua", query["hd"]);
        Assert.False(string.IsNullOrEmpty(query["state"]));
        Assert.False(string.IsNullOrEmpty(query["nonce"]));
    }

    [Fact]
    public async Task ValidLoginCreatesPrivateSessionAndLocalSignoutRemovesIt()
    {
        using var factory = new LoginWebFactory(); using var client = factory.Browser();
        var callback = await CompleteLogin(factory, client);
        Assert.Equal("/account", callback.Headers.Location!.OriginalString);
        var cookie = callback.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-KSEMatch.Session="));
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("unused-test-token", cookie);
        Assert.DoesNotContain("tester@", cookie);
        var page = await client.GetAsync("/account");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("tester@kse.org.ua", await page.Content.ReadAsStringAsync());
        Assert.True(page.Headers.CacheControl!.NoStore);
        Assert.True(page.Headers.CacheControl.NoCache);
        var csrf = await AntiforgeryToken(client, "/account");
        var logout = await client.PostAsync("/account?handler=SignOut", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["__RequestVerificationToken"] = csrf }));
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);
        Assert.Equal("/login", (await client.GetAsync("/account")).Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("wrong-email")]
    [InlineData("wrong-hd")]
    [InlineData("unverified")]
    [InlineData("missing-verification")]
    [InlineData("malformed-verification")]
    [InlineData("wrong-audience")]
    [InlineData("wrong-issuer")]
    [InlineData("expired")]
    [InlineData("wrong-signature")]
    [InlineData("wrong-nonce")]
    public async Task InvalidGoogleIdentityCannotCreateSession(string fault)
    {
        using var factory = new LoginWebFactory();
        switch (fault)
        {
            case "wrong-email": factory.Email = "tester@gmail.com"; break;
            case "wrong-hd": factory.HostedDomain = "attacker.com"; break;
            case "unverified": factory.Verified = false; break;
            case "missing-verification": factory.OmitEmailVerification = true; break;
            case "malformed-verification": factory.EmailVerificationOverride = "yes"; break;
            case "wrong-audience": factory.Audience = "another-app"; break;
            case "wrong-issuer": factory.Issuer = "https://attacker.com"; break;
            case "expired": factory.Expired = true; break;
            case "wrong-signature": factory.WrongSignature = true; break;
            case "wrong-nonce": factory.WrongNonce = true; break;
        }
        using var client = factory.Browser();
        var callback = await CompleteLogin(factory, client);
        Assert.StartsWith("/login-error", callback.Headers.Location!.OriginalString);
        Assert.Equal("/login", (await client.GetAsync("/account")).Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("new.student@kse.org.ua")]
    [InlineData("teacher@kse.org.ua")]
    public async Task AnyVerifiedKseAccountCanSignInWithoutAnInvitation(string email)
    {
        using var factory = new LoginWebFactory { Email = email };
        using var client = factory.Browser();

        var callback = await CompleteLogin(factory, client);

        Assert.Equal("/account", callback.Headers.Location!.OriginalString);
        var account = await client.GetAsync("/account");
        Assert.Equal(HttpStatusCode.OK, account.StatusCode);
        Assert.Contains(email, await account.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CancelledLoginIsExplainedAndRemainsSignedOut()
    {
        using var factory = new LoginWebFactory(); using var client = factory.Browser();
        var url = await StartLogin(factory, client);
        var state = QueryHelpers.ParseQuery(url.Query)["state"].ToString();
        var callback = await client.GetAsync(QueryHelpers.AddQueryString("/signin-google", new Dictionary<string, string?>
        { ["error"] = "access_denied", ["state"] = state }));
        Assert.Equal("/login-error?reason=cancelled", callback.Headers.Location!.OriginalString);
        Assert.Equal("/login", (await client.GetAsync("/account")).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task MissingStateAndCsrfAreRejected()
    {
        using var factory = new LoginWebFactory(); using var client = factory.Browser();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/login?handler=Google", new FormUrlEncodedContent([]))).StatusCode);
        var callback = await client.GetAsync("/signin-google?code=forged&state=forged");
        Assert.StartsWith("/login-error", callback.Headers.Location!.OriginalString);
        Assert.Equal("/login", (await client.GetAsync("/account")).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task ExpiredSessionCannotAccessAccount()
    {
        using var factory = new LoginWebFactory(); using var client = factory.Browser();
        await CompleteLogin(factory, client);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/account")).StatusCode);
        factory.Clock.Advance(TimeSpan.FromHours(13));
        Assert.Equal("/login", (await client.GetAsync("/account")).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task SessionFromPreviousProcessCannotBeReused()
    {
        using var first = new LoginWebFactory(); using var firstBrowser = first.Browser();
        var response = await CompleteLogin(first, firstBrowser);
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-KSEMatch.Session=")).Split(';')[0];
        using var second = new LoginWebFactory(); using var secondBrowser = second.Browser();
        secondBrowser.DefaultRequestHeaders.Add("Cookie", cookie);
        Assert.Equal("/login", (await secondBrowser.GetAsync("/account")).Headers.Location!.OriginalString);
    }

    private static async Task<(string Cookie, string RequestToken)> FormFromPreviousProcess()
    {
        using var previous = new LoginWebFactory();
        using var browser = previous.Browser();
        var response = await browser.GetAsync("/login");
        var cookie = response.Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith("__Host-KSEMatch.Antiforgery=")).Split(';')[0];
        return (cookie, ReadRequestToken(await response.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task RefreshAfterRestartReplacesStaleCookieAndAllowsLogin()
    {
        var oldForm = await FormFromPreviousProcess();
        using var restarted = new LoginWebFactory();
        using var browser = restarted.Browser();
        using var refresh = new HttpRequestMessage(HttpMethod.Get, "/login");
        refresh.Headers.Add("Cookie", oldForm.Cookie);

        var page = await browser.SendAsync(refresh);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var replacement = page.Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith("__Host-KSEMatch.Antiforgery=")).Split(';')[0];
        Assert.NotEqual(oldForm.Cookie, replacement);
        var freshToken = ReadRequestToken(await page.Content.ReadAsStringAsync());
        var login = await CompleteLogin(restarted, browser, freshToken);
        Assert.Equal("/account", login.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/account")).StatusCode);
    }

    [Fact]
    public async Task FormLeftOpenAcrossRestartIsRejectedAndExplainsHowToRecover()
    {
        var oldForm = await FormFromPreviousProcess();
        using var restarted = new LoginWebFactory();
        using var browser = restarted.Browser();
        using var stalePost = new HttpRequestMessage(HttpMethod.Post, "/login?handler=Google")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            { ["__RequestVerificationToken"] = oldForm.RequestToken })
        };
        stalePost.Headers.Add("Cookie", oldForm.Cookie);

        var rejected = await browser.SendAsync(stalePost);

        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        Assert.Null(rejected.Headers.Location); // No login challenge is issued for an invalid form.
        var html = await rejected.Content.ReadAsStringAsync();
        Assert.Contains("Please refresh the form.", html);
        Assert.Contains("/login", html);
        Assert.DoesNotContain("CryptographicException", html);
        Assert.Equal("/login", (await browser.GetAsync("/account")).Headers.Location!.OriginalString);

        var recovered = await CompleteLogin(restarted, browser);
        Assert.Equal("/account", recovered.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/account")).StatusCode);
    }

    [Fact]
    public async Task HostSpoofingIsRejectedAndSecurityHeadersArePresent()
    {
        using var factory = new LoginWebFactory(); using var client = factory.Browser();
        var response = await client.GetAsync("/");
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Contains("form-action 'self' https://accounts.google.com", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        using var spoof = new HttpRequestMessage(HttpMethod.Get, "/");
        spoof.Headers.Host = "attacker.com";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.SendAsync(spoof)).StatusCode);
    }
}
