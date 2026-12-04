using System.Net;
using KSEMatch.TestSupport;
using Microsoft.AspNetCore.WebUtilities;

namespace KSEMatch.Web.IntegrationTests;

public sealed class SlackLoginTests
{
    private const string Team = "T012ABCDEF";
    private const string Member = "U012ABCDEF";

    private static LoginWebFactory Setup(MemoryEventFlowStore store) => new()
    {
        EventStore = store,
        ConfigurationOverrides =
        {
            ["Authentication:Slack:ClientId"] = "test-slack-client",
            ["Authentication:Slack:ClientSecret"] = "test-slack-secret",
            ["EventFlow:SlackWorkspaceId"] = Team
        }
    };

    private static async Task<HttpResponseMessage> CompleteSlack(LoginWebFactory factory, HttpClient browser,
        string page = "/login", string handler = "Slack", bool create = false)
    {
        var token = await LoginFlowTests.AntiforgeryToken(browser, page);
        var challenge = await browser.PostAsync(page + "?handler=" + handler, new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = token, ["newAccount"] = create.ToString() }));
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        var location = challenge.Headers.Location!;
        Assert.Equal("https://slack.com/openid/connect/authorize", location.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(location.Query);
        Assert.Equal(Team, query["team"].ToString());
        Assert.Equal("https://localhost:7147/signin-slack", query["redirect_uri"].ToString());
        factory.Nonce = query["nonce"].ToString();
        factory.Issuer = "https://slack.com";
        factory.Audience = "test-slack-client";
        factory.Subject = Member;
        factory.SlackTeam ??= Team;
        return await browser.GetAsync(QueryHelpers.AddQueryString("/signin-slack", new Dictionary<string, string?>
        {
            ["state"] = query["state"].ToString(), ["code"] = "fake-code"
        }));
    }

    [Fact]
    public async Task ExistingUserCanLinkAndSignInWithoutCreatingAnotherAccount()
    {
        var store = new MemoryEventFlowStore();
        using var factory = Setup(store);
        using var googleBrowser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, googleBrowser);
        var user = Assert.Single(store.Users.Values);
        Assert.Equal("/profile?slack=connected", (await CompleteSlack(factory, googleBrowser, "/profile", "ConnectSlack")).Headers.Location?.OriginalString);
        Assert.Equal(Member, user.SlackMemberId);
        Assert.False(user.IsPublished);
        using var slackBrowser = factory.Browser();
        Assert.Equal("/profile", (await CompleteSlack(factory, slackBrowser)).Headers.Location?.OriginalString);
        Assert.Contains("KSE Slack connected", await slackBrowser.GetStringAsync("/profile"));
        Assert.Same(user, Assert.Single(store.Users.Values));
    }

    [Fact]
    public async Task UnlinkedSignInNeedsExplicitAccountCreation()
    {
        var store = new MemoryEventFlowStore();
        using var factory = Setup(store);
        using var browser = factory.Browser();
        Assert.Equal("/login?slack=unlinked", (await CompleteSlack(factory, browser)).Headers.Location?.OriginalString);
        Assert.Empty(store.Users);
        Assert.Equal("/profile", (await CompleteSlack(factory, browser, create: true)).Headers.Location?.OriginalString);
        Assert.Equal(Member, Assert.Single(store.Users.Values).VerifiedSlackMemberId);
    }

    [Theory]
    [InlineData("T999ABCDEF", "tester@kse.org.ua", true)]
    [InlineData(Team, "tester@example.com", true)]
    [InlineData(Team, "tester@kse.org.ua", false)]
    public async Task WrongWorkspaceOrUnverifiedKseEmailCannotCreateAnAccount(string team, string email, bool verified)
    {
        var store = new MemoryEventFlowStore();
        using var factory = Setup(store);
        factory.SlackTeam = team;
        factory.Email = email;
        factory.Verified = verified;
        using var browser = factory.Browser();
        Assert.Equal("/login?slack=ineligible", (await CompleteSlack(factory, browser, create: true)).Headers.Location?.OriginalString);
        Assert.Empty(store.Users);
    }
}
