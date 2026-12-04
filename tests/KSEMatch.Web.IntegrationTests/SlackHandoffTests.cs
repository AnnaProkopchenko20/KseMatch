using System.Net;
using KSEMatch.Application.Models;
using KSEMatch.TestSupport;

namespace KSEMatch.Web.IntegrationTests;

public sealed class SlackHandoffTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SingleContactPageOffersLinksImmediatelyAndTracksOnlyAnExplicitContactPost(bool nativeConfigured)
    {
        var store = new MemoryEventFlowStore();
        var item = new CommunityEvent { Id = Guid.NewGuid(), Title = "Contact test", IsPublished = true };
        store.Events[item.Id] = item;
        var peer = new UserAccount { Id = Guid.NewGuid(), DisplayName = "Peer", SlackMemberId = "U112ABCDEF", IsPublished = true };
        store.Users[peer.Id] = peer;
        store.Interests[(peer.Id, item.Id)] = new() { UserId = peer.Id, EventId = item.Id, IsActive = true };
        using var factory = new LoginWebFactory { EventStore = store };
        factory.ConfigurationOverrides["EventFlow:SlackWorkspaceId"] = nativeConfigured ? "T012ABCDEF" : "";
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        var path = $"/events/{item.Id}";
        var token = await LoginFlowTests.AntiforgeryToken(browser, path);
        var response = await browser.PostAsync(path+"?handler=Contact", new FormUrlEncodedContent(new Dictionary<string,string>
            { ["__RequestVerificationToken"] = token, ["personId"] = peer.Id.ToString(), ["url"] = "https://attacker.example" }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var destination = $"/people/{peer.Id}?eventId={item.Id}";
        Assert.Equal(destination, response.Headers.Location!.OriginalString);
        var page = await browser.GetStringAsync(destination);
        Assert.Contains("https://example-kse.slack.com/team/U112ABCDEF", page);
        Assert.Equal(nativeConfigured, page.Contains("slack://user?team=T012ABCDEF&amp;id=U112ABCDEF", StringComparison.Ordinal));
        Assert.DoesNotContain("attacker.example", page);
        Assert.Contains("Open on web", page); Assert.Contains("Back to event", page);
        Assert.DoesNotContain("Continue to Slack", page); Assert.DoesNotContain("Slack member ID:", page);
        Assert.DoesNotContain(store.Usage, u => u.Action == "contact_attempt");
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync(destination+"&handler=Contact",
            new FormUrlEncodedContent(new Dictionary<string,string>()))).StatusCode);
        token = await LoginFlowTests.AntiforgeryToken(browser, destination);
        response = await browser.PostAsync(destination+"&handler=Contact", new FormUrlEncodedContent(new Dictionary<string,string>
            { ["__RequestVerificationToken"] = token, ["url"] = "https://attacker.example" }));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await browser.GetStringAsync(destination);
        Assert.Single(store.Usage, u => u.Action == "contact_attempt"); // GET/reloads do not inflate attempts.
        store.Interests[(peer.Id, item.Id)].IsActive = false;
        page = await browser.GetStringAsync(destination);
        Assert.DoesNotContain("data-contact-link", page);
        response = await browser.PostAsync(destination+"&handler=Contact", new FormUrlEncodedContent(new Dictionary<string,string>
            { ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Single(store.Usage, u => u.Action == "contact_attempt");
    }

    [Fact]
    public async Task HandoffRejectsHiddenCreatorsAndCannotBeUsedAfterCompletion()
    {
        var store = new MemoryEventFlowStore();
        var peer = new UserAccount { Id = Guid.NewGuid(), DisplayName = "Creator", SlackMemberId = "U112ABCDEF", IsPublished = true };
        store.Users[peer.Id] = peer;
        var item = new CommunityEvent { Id = Guid.NewGuid(), CreatorId = peer.Id, Title = "Own announcement", IsPublished = true };
        store.Events[item.Id] = item;
        using var factory = new LoginWebFactory { EventStore = store }; using var browser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, browser);
        var path = $"/events/{item.Id}/contact/{peer.Id}";
        var legacy = await browser.GetAsync(path);
        Assert.Equal(HttpStatusCode.Redirect, legacy.StatusCode);
        Assert.Equal($"/people/{peer.Id}?eventId={item.Id}", legacy.Headers.Location!.OriginalString);
        peer.IsPublished = false;
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(path)).StatusCode);
        peer.IsPublished = true; item.OutcomeConfirmedEndedAt = factory.Clock.GetUtcNow();
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(path)).StatusCode);
        Assert.DoesNotContain(store.Usage, u => u.Action == "contact_attempt");
    }
}
