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

    private static async Task<HttpResponseMessage> CompleteSlack(LoginWebFactory factory, HttpClient browser)
    {
        var token = await LoginFlowTests.AntiforgeryToken(browser, "/profile");
        var challenge = await browser.PostAsync("/profile?handler=ConnectSlack", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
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
    public async Task GoogleUserCanLinkSlackAndPublishWithoutEnteringAnId()
    {
        var store = new MemoryEventFlowStore();
        using var factory = Setup(store);
        using var googleBrowser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, googleBrowser);
        var user = Assert.Single(store.Users.Values);
        Assert.Equal("/profile?slack=connected", (await CompleteSlack(factory, googleBrowser)).Headers.Location?.OriginalString);
        Assert.Equal(Member, user.SlackMemberId);
        Assert.False(user.IsPublished);
        Assert.Contains("KSE Slack connected", await googleBrowser.GetStringAsync("/profile"));
        var saved = await googleBrowser.PostAsync("/profile", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await LoginFlowTests.AntiforgeryToken(googleBrowser, "/profile"),
            ["DisplayName"] = "Tester", ["Publish"] = "true"
        }));
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.True(user.IsPublished);
        Assert.Same(user, Assert.Single(store.Users.Values));
    }

    [Fact]
    public async Task SlackIsOnlyOfferedFromTheProfileAndPostedMemberIdsAreIgnored()
    {
        var store = new MemoryEventFlowStore();
        using var factory = Setup(store);
        using var browser = factory.Browser();
        var login = await browser.GetStringAsync("/login");
        Assert.DoesNotContain("Sign in with Slack", login);
        Assert.DoesNotContain("Create an account with Slack", login);
        var response = await browser.PostAsync("/login?handler=Slack", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = LoginFlowTests.ReadRequestToken(login), ["newAccount"] = "true"
        }));
        Assert.Null(response.Headers.Location);
        Assert.Empty(store.Users);
        await LoginFlowTests.CompleteLogin(factory, browser);
        var profile = await browser.GetStringAsync("/profile");
        Assert.Contains("Connect Slack", profile);
        Assert.DoesNotContain("name=\"SlackMemberId\"", profile);
        var save = await browser.PostAsync("/profile", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = LoginFlowTests.ReadRequestToken(profile),
            ["DisplayName"] = "Tester", ["Publish"] = "true", ["SlackMemberId"] = Member
        }));
        Assert.Contains("Connect Slack before publishing", await save.Content.ReadAsStringAsync());
        var user = Assert.Single(store.Users.Values);
        Assert.Empty(user.SlackMemberId);
        Assert.False(user.IsPublished);
    }

    [Theory]
    [InlineData("T999ABCDEF", "tester@kse.org.ua", true)]
    [InlineData(Team, "tester@example.com", true)]
    [InlineData(Team, "tester@kse.org.ua", false)]
    public async Task WrongWorkspaceOrUnverifiedKseEmailCannotLinkSlack(string team, string email, bool verified)
    {
        var store = new MemoryEventFlowStore();
        using var factory = Setup(store);
        using var browser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, browser);
        factory.SlackTeam = team;
        factory.Email = email;
        factory.Verified = verified;
        Assert.Equal("/profile?slack=ineligible", (await CompleteSlack(factory, browser)).Headers.Location?.OriginalString);
        Assert.Null(Assert.Single(store.Users.Values).VerifiedSlackMemberId);
    }
}
