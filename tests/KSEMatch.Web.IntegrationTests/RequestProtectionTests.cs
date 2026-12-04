using System.Net;
using KSEMatch.TestSupport;
using KSEMatch.Web.Configuration;
using KSEMatch.Web.Middleware;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace KSEMatch.Web.IntegrationTests;

public sealed class RequestProtectionTests
{
    [Fact]
    public async Task EmptySlackContactShowsValidationInsteadOfCrashingTheProfilePreview()
    {
        var store = new MemoryEventFlowStore();
        using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        var response = await browser.PostAsync("/profile", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await LoginFlowTests.AntiforgeryToken(browser, "/profile"),
            ["DisplayName"] = "Student", ["SlackMemberId"] = "", ["Publish"] = "true"
        }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Please complete", await response.Content.ReadAsStringAsync());
        Assert.False(Assert.Single(store.Users.Values).IsPublished);
    }

    [Fact]
    public async Task GlobalBudgetRejectsBeforeDatabaseAndKeepsHealthAndAssetsAvailable()
    {
        using var factory = new LoginWebFactory();
        factory.ConfigurationOverrides["RequestProtection:TotalRequestsPerMinute"] = "2";
        using var browser = factory.Browser();
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/privacy")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/privacy")).StatusCode);
        browser.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.44");
        var rejected = await browser.GetAsync("/privacy");
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.NotNull(rejected.Headers.RetryAfter);
        Assert.Contains("Please wait", await rejected.Content.ReadAsStringAsync());
        Assert.Equal("healthy", await browser.GetStringAsync("/healthz"));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/css/site.css")).StatusCode);
    }

    [Fact]
    public async Task SignInBudgetDoesNotBreakTheCallbackForAnAlreadyStartedLogin()
    {
        using var factory = new LoginWebFactory();
        factory.ConfigurationOverrides["RequestProtection:SignInStartsPerMinute"] = "1";
        using var browser = factory.Browser();
        var token = await LoginFlowTests.AntiforgeryToken(browser, "/login");
        FormUrlEncodedContent Form() => new(new Dictionary<string, string> { ["__RequestVerificationToken"] = token });
        var challenge = await browser.PostAsync("/login?handler=Google", Form());
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await browser.PostAsync("/login/?handler=Google", Form())).StatusCode);
        var query = QueryHelpers.ParseQuery(challenge.Headers.Location!.Query);
        factory.Nonce = query["nonce"].ToString();
        var callback = await browser.GetAsync(QueryHelpers.AddQueryString("/signin-google", new Dictionary<string, string?>
        { ["code"] = "test-code", ["state"] = query["state"].ToString() }));
        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal("/account", callback.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task WriteBudgetIsSharedAcrossBrowsersForAnAccountButNotOtherAccounts()
    {
        var store = new MemoryEventFlowStore();
        using var factory = new LoginWebFactory { EventStore = store };
        factory.ConfigurationOverrides["RequestProtection:WritesPerUserPerMinute"] = "1";
        using var first = factory.Browser(); using var second = factory.Browser(); using var other = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, first);
        await LoginFlowTests.CompleteLogin(factory, second);
        factory.Subject = "other-account";
        await LoginFlowTests.CompleteLogin(factory, other);
        async Task<HttpResponseMessage> Save(HttpClient browser, string name) => await browser.PostAsync("/profile", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await LoginFlowTests.AntiforgeryToken(browser, "/profile"),
            ["DisplayName"] = name, ["SlackMemberId"] = "U012ABCDEF", ["Publish"] = "true"
        }));
        Assert.Equal(HttpStatusCode.Redirect, (await Save(first, "First save")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Save(second, "Rejected save")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await Save(other, "Other account")).StatusCode);
        Assert.DoesNotContain(store.Users.Values, x => x.DisplayName == "Rejected save");
    }

    [Fact]
    public async Task OversizedBodyAndOversizedFormFieldAreRejectedWithoutServerError()
    {
        using var factory = new LoginWebFactory(); using var browser = factory.Browser();
        var oversized = await browser.PostAsync("/profile", new StringContent(new string('x', RequestProtectionOptions.MaximumBodyBytes + 1)));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, oversized.StatusCode);
        var token = await LoginFlowTests.AntiforgeryToken(browser, "/login");
        var field = await browser.PostAsync("/login?handler=Google", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["__RequestVerificationToken"] = token, ["padding"] = new string('x', 20000) }));
        Assert.Equal(HttpStatusCode.BadRequest, field.StatusCode);
    }

    [Fact]
    public async Task PublicAssetsCanBeCachedButAccountHtmlCannot()
    {
        using var factory = new LoginWebFactory(); using var browser = factory.Browser();
        var asset = await browser.GetAsync("/css/site.css");
        Assert.True(asset.Headers.CacheControl!.Public);
        Assert.Equal(TimeSpan.FromHours(1), asset.Headers.CacheControl.MaxAge);
        Assert.False(asset.Headers.CacheControl.NoStore);
        Assert.Empty(asset.Headers.Pragma);
        await LoginFlowTests.CompleteLogin(factory, browser);
        Assert.True((await browser.GetAsync("/account")).Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task ConcurrencyIsBoundedWithoutQueueAndPermitsAreReleased()
    {
        using var limits = new RequestAdmissionLimits(Options.Create(new RequestProtectionOptions { ConcurrentRequests = 1 }));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var middleware = new RequestAdmissionMiddleware(async _ => { entered.TrySetResult(); await release.Task; });
        DefaultHttpContext Context() { var context = new DefaultHttpContext(); context.Response.Body = new MemoryStream(); return context; }
        var first = middleware.InvokeAsync(Context(), limits);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            var rejected = Context(); await middleware.InvokeAsync(rejected, limits);
            Assert.Equal(StatusCodes.Status429TooManyRequests, rejected.Response.StatusCode);
        }
        finally { release.TrySetResult(); await first; }
        var accepted = Context(); await middleware.InvokeAsync(accepted, limits);
        Assert.Equal(StatusCodes.Status200OK, accepted.Response.StatusCode);
        var failed = new RequestAdmissionMiddleware(_ => throw new InvalidOperationException("Test failure"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => failed.InvokeAsync(Context(), limits));
        await middleware.InvokeAsync(Context(), limits);
    }
}
