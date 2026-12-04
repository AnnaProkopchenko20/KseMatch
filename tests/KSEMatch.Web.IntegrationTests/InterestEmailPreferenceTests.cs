using System.Net;
using KSEMatch.TestSupport;

namespace KSEMatch.Web.IntegrationTests;

public sealed class InterestEmailPreferenceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnlyOptedInUsersHaveTheirVerifiedEmailStored(bool enabled)
    {
        var store = new MemoryEventFlowStore();
        using var factory = new LoginWebFactory { EventStore = store };
        factory.ConfigurationOverrides["Email:Enabled"] = enabled.ToString();
        factory.ConfigurationOverrides["Email:BrevoApiKey"] = "test-key";
        factory.ConfigurationOverrides["Email:FromAddress"] = "sender@example.com";
        using var browser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, browser);
        var user = Assert.Single(store.Users.Values);
        Assert.Null(user.InterestNotificationEmail);
        var profile = await browser.GetStringAsync("/profile");
        Assert.Equal(enabled, profile.Contains("Turn on event emails", StringComparison.Ordinal));

        async Task<HttpResponseMessage> Save(bool receive) => await browser.PostAsync("/profile?handler=InterestEmail",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = await LoginFlowTests.AntiforgeryToken(browser, "/profile"),
                ["receiveInterestEmail"] = receive.ToString(),
                ["email"] = "someone-else@example.com"
            }));

        Assert.Equal(enabled ? HttpStatusCode.Redirect : HttpStatusCode.BadRequest, (await Save(true)).StatusCode);
        Assert.Equal(enabled ? factory.Email : null, user.InterestNotificationEmail);
        if (enabled) Assert.Equal(HttpStatusCode.Redirect, (await Save(false)).StatusCode);
        Assert.Null(user.InterestNotificationEmail);
    }
}
