using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using KSEMatch.Application.Models;
using KSEMatch.Infrastructure.Persistence;
using KSEMatch.Infrastructure.Security;
using KSEMatch.TestSupport;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace KSEMatch.Web.IntegrationTests;

public sealed class EventFlowHttpTests
{
    private static MemoryEventFlowStore Sample()
    {
        var store = new MemoryEventFlowStore();
        var item = new CommunityEvent { Id = Guid.NewGuid(), Title = "A real flow with test data", Description = "Discussion with peers", Location = "Test campus",
            IsPublished = true, StartsAt = DateTimeOffset.UtcNow.AddDays(2), EndsAt = DateTimeOffset.UtcNow.AddDays(2).AddHours(1) };
        store.Events.Add(item.Id, item); return store;
    }

    private static async Task<HttpResponseMessage> Post(HttpClient client, string page, string handler, Dictionary<string, string>? values = null)
    {
        values ??= [];
        values["__RequestVerificationToken"] = await LoginFlowTests.AntiforgeryToken(client, page);
        return await client.PostAsync(page + handler, new FormUrlEncodedContent(values));
    }

    [Fact]
    public async Task SignedInPrivacyAndEventsUseTheSameNavigationAndProfileDestination()
    {
        using var factory = new LoginWebFactory { EventStore = Sample() };
        using var browser = factory.Browser();
        var signedOut = await browser.GetStringAsync("/privacy");
        Assert.Contains("How it works", signedOut);
        Assert.Contains("Why KSEMatch", signedOut);
        await LoginFlowTests.CompleteLogin(factory, browser);

        foreach (var path in new[] { "/events", "/privacy" })
        {
            var html = await browser.GetStringAsync(path);
            Assert.Contains("class=\"community-shell\"", html);
            Assert.Contains("aria-label=\"My profile and account\"", html);
            Assert.DoesNotContain("How it works", html);
            Assert.DoesNotContain("Why KSEMatch", html);
            Assert.Equal(path == "/events", html.Contains("Post an event"));
        }

        Assert.Equal("/profile", (await browser.GetAsync("/account")).Headers.Location?.OriginalString);
        var profile = await browser.GetStringAsync("/profile");
        Assert.Contains("Save profile", profile);
        Assert.Contains("Account settings", profile);
        Assert.True(profile.IndexOf("Save profile", StringComparison.Ordinal) <
            profile.IndexOf("Account settings", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EventSearchCombinesFiltersAndUsesOnlyVisibleInterestedPeople()
    {
        var store = Sample();
        var match = store.Events.Values.Single();
        match.Title = "Riverside skate";
        match.Description = "Skating for beginners";
        match.Location = "River Mall";
        match.Category = EventCategory.SportsAndRecreation;
        var hiddenPersonEvent = new CommunityEvent
        {
            Id = Guid.NewGuid(), Title = "Second skating session", Location = match.Location,
            Category = match.Category, IsPublished = true
        };
        store.Events.Add(hiddenPersonEvent.Id, hiddenPersonEvent);
        var visible = new UserAccount { Id = Guid.NewGuid(), DisplayName = "Marta", IsPublished = true };
        var hidden = new UserAccount { Id = Guid.NewGuid(), DisplayName = "Marta Hidden" };
        store.Users.Add(visible.Id, visible);
        store.Users.Add(hidden.Id, hidden);
        store.Interests.Add((visible.Id, match.Id), new() { UserId = visible.Id, EventId = match.Id, IsActive = true });
        store.Interests.Add((hidden.Id, hiddenPersonEvent.Id), new() { UserId = hidden.Id, EventId = hiddenPersonEvent.Id, IsActive = true });
        using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, browser);

        var html = await browser.GetStringAsync("/events?search=SKATING&place=river&category=3&person=marta");
        Assert.Contains("1 event found", html);
        Assert.Contains(match.Title, html);
        Assert.DoesNotContain(hiddenPersonEvent.Title, html);
        Assert.Contains("Clear search and filters", html);
        Assert.Contains("No events match your search", await browser.GetStringAsync("/events?person=Marta%20Hidden"));
        Assert.Contains("No events match your search", await browser.GetStringAsync("/events?past=true&search=skating"));
    }

    [Fact]
    public async Task EventListExposesWholeCardDestinationAndScannableScheduleAndVenue()
    {
        var store = Sample(); var item = store.Events.Values.Single();
        using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        var html = await browser.GetStringAsync("/events");
        var card = System.Text.RegularExpressions.Regex.Match(html, "<a class=\"event-card\"[\\s\\S]*?</a>").Value;
        Assert.NotEmpty(card);
        Assert.Contains("href=\"/events/" + item.Id + "\"", card);
        Assert.Contains("<dt>When</dt>", card); Assert.Contains("<dt>Where</dt>", card);
        Assert.Contains(item.Location, card); Assert.Contains("(Kyiv)", card);
        Assert.True(card.IndexOf("<dt>When</dt>", StringComparison.Ordinal) < card.IndexOf(item.Description, StringComparison.Ordinal));
        Assert.Contains("View event", card); Assert.DoesNotContain("<button", card);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(card, "<a\\s").Cast<System.Text.RegularExpressions.Match>());
        var details = await browser.GetStringAsync("/events/" + item.Id);
        Assert.Contains("About this event", details);
        Assert.Contains("class=\"event-facts\"", details);
    }

    [Theory]
    [InlineData(6, "Sun, 6 Dec 2026")]
    [InlineData(18, "Fri, 18 Dec 2026")]
    public async Task DateOnlyEventsShowConfirmedDateAndUnknownTime(int day, string expectedDate)
    {
        var store = Sample();
        var item = store.Events.Values.Single();
        item.StartsAt = null;
        item.EndsAt = null;
        item.ScheduledDate = new DateOnly(2026, 12, day);
        using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, browser);

        foreach (var path in new[] { "/events", $"/events/{item.Id}" })
        {
            var html = await browser.GetStringAsync(path);
            Assert.Contains(expectedDate, html);
            Assert.Contains("Time to be confirmed", html);
            Assert.DoesNotContain("Date to be confirmed", html);
            Assert.DoesNotContain("00:00", html);
        }
    }

    [Fact]
    public async Task TwoPeopleCanPublishJoinAndContactWithoutLeakingEmail()
    {
        var store = Sample(); var item = store.Events.Values.Single();
        using var first = new LoginWebFactory { EventStore = store, Subject = "first", Email = "first@kse.org.ua" };
        using var second = new LoginWebFactory { EventStore = store, Subject = "second", Email = "second@kse.org.ua" };
        using var a = first.Browser(); using var b = second.Browser();
        await LoginFlowTests.CompleteLogin(first, a, savedSlack: "U012ABCDEF");
        await LoginFlowTests.CompleteLogin(second, b, savedSlack: "U112ABCDEF");
        Assert.Equal(HttpStatusCode.Redirect, (await Post(a, "/profile", "", new() { ["DisplayName"] = "First", ["SlackMemberId"] = "U012ABCDEF", ["Publish"] = "true" })).StatusCode);
        await Post(b, "/profile", "", new() { ["DisplayName"] = "<script>Peer</script>", ["SlackMemberId"] = "U112ABCDEF", ["Publish"] = "true" });
        var path = "/events/" + item.Id;
        await Post(a, path, "?handler=Interest", new() { ["interested"] = "true" });
        await Post(a, path, "?handler=Interest", new() { ["interested"] = "true" });
        await Post(b, path, "?handler=Interest", new() { ["interested"] = "true" });
        Assert.Equal(2, store.Interests.Count);
        Assert.Equal(2, store.Usage.Count(x => x.Action == "interest_joined"));
        var html = await a.GetStringAsync(path);
        Assert.Contains("&lt;script&gt;Peer&lt;/script&gt;", html);
        Assert.DoesNotContain("second@kse.org.ua", html); Assert.DoesNotContain("GoogleSubject", html);
        var peer = store.Users.Values.Single(x => x.GoogleSubject == "second");
        var contact = await Post(a, path, "?handler=Contact", new() { ["personId"] = peer.Id.ToString(), ["url"] = "https://attacker.com" });
        Assert.Equal($"/people/{peer.Id}?eventId={item.Id}", contact.Headers.Location!.OriginalString);
        var handoff = await a.GetStringAsync(contact.Headers.Location);
        Assert.Contains("https://example-kse.slack.com/team/U112ABCDEF", handoff);
        Assert.DoesNotContain(store.Usage, x => x.Action == "contact_attempt");
        var handoffPath = contact.Headers.Location.OriginalString;
        Assert.Equal(HttpStatusCode.NoContent, (await Post(a, handoffPath, "&handler=Contact")).StatusCode);
        Assert.Single(store.Usage, x => x.Action == "contact_attempt");
        Assert.Empty(store.CheckIns);
        await Post(b, path, "?handler=Interest", new() { ["interested"] = "false" });
        Assert.DoesNotContain("&lt;script&gt;Peer&lt;/script&gt;", await a.GetStringAsync(path));
    }

    [Fact]
    public async Task ForgedProfileOwnerIsIgnoredAndProfileHidingWithdrawsInterest()
    {
        var store = Sample();
        using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        var owner = store.Users.Values.Single();
        var other = new UserAccount { Id = Guid.NewGuid(), DisplayName = "Other", GoogleSubject = "other" }; store.Users.Add(other.Id, other);
        Assert.Single(store.Users.Values, user => user.Id != other.Id).SlackMemberId = "U012ABCDEF";
        await Post(browser, "/profile", "", new() { ["DisplayName"] = "Mine", ["Publish"] = "true", ["UserId"] = other.Id.ToString() });
        Assert.Equal("Mine", owner.DisplayName); Assert.Equal("Other", other.DisplayName);
        var item = store.Events.Values.Single(); var path = "/events/" + item.Id;
        await Post(browser, path, "?handler=Interest", new() { ["interested"] = "true" });
        await Post(browser, "/profile", "", new() { ["DisplayName"] = "Mine", ["SlackMemberId"] = "U012ABCDEF", ["Publish"] = "false" });
        Assert.False(store.Interests[(owner.Id, item.Id)].IsActive);
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync("/people/" + owner.Id)).StatusCode);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task IncompleteEventsCanBeDiscoveredJoinedAndContacted(bool missingStart, bool missingEnd)
    {
        var store = Sample(); var item = store.Events.Values.Single();
        if (missingStart) item.StartsAt = null;
        if (missingEnd) item.EndsAt = null;
        item.Description = ""; item.Location = "";
        using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        var user = store.Users.Values.Single();
        var path = "/events/" + item.Id;
        Assert.Contains(item.Title, await browser.GetStringAsync("/events"));
        var html = await browser.GetStringAsync(path);
        Assert.Contains("to be confirmed", html);
        Assert.Contains("Location to be confirmed", html);
        Assert.Contains("More details will be added soon.", html);
        Assert.Contains("I'm interested", html);
        Assert.False(user.IsPublished);

        var denied = await Post(browser, path, "?handler=Interest", new() { ["interested"] = "true" });
        Assert.Contains("Save and publish", await denied.Content.ReadAsStringAsync());
        Assert.Empty(store.Interests);
        user.SlackMemberId = "U012ABCDEF";
        await Post(browser, "/profile", "", new() { ["DisplayName"] = "Student", ["Publish"] = "true" });
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, path, "?handler=Interest", new() { ["interested"] = "true" })).StatusCode);
        Assert.True(store.Interests[(user.Id, item.Id)].IsActive);

        var peer = new UserAccount { Id = Guid.NewGuid(), DisplayName = "Peer", SlackMemberId = "W012ABCDEF", IsPublished = true };
        store.Users.Add(peer.Id, peer);
        store.Interests[(peer.Id, item.Id)] = new() { UserId = peer.Id, EventId = item.Id, IsActive = true };
        var profile = await browser.GetStringAsync($"/people/{peer.Id}?eventId={item.Id}");
        Assert.Contains("Open on web", profile);
        var contact = await Post(browser, path, "?handler=Contact", new() { ["personId"] = peer.Id.ToString() });
        Assert.Equal($"/people/{peer.Id}?eventId={item.Id}", contact.Headers.Location!.OriginalString);
        Assert.Contains("https://example-kse.slack.com/team/W012ABCDEF", await browser.GetStringAsync(contact.Headers.Location));
        if (missingEnd)
        {
            var checkIn = await browser.GetStringAsync(path + "/check-in");
            Assert.Contains("Update your plans", checkIn);
            Assert.DoesNotContain("name=\"Outcome\"", checkIn);
            Assert.DoesNotContain("name=\"AttendedTogether\"", checkIn);
        }
    }

    [Fact]
    public async Task UndatedEventsRemainDiscoverableAndKnownPastStartsAreArchivedWithoutAnEndTime()
    {
        var store = Sample(); var future = store.Events.Values.Single();
        var undated = new CommunityEvent { Id = Guid.NewGuid(), Title = "Date pending", IsPublished = true };
        var past = new CommunityEvent { Id = Guid.NewGuid(), Title = "Started with no end", IsPublished = true, StartsAt = DateTimeOffset.UtcNow.AddDays(-1) };
        var draft = new CommunityEvent { Id = Guid.NewGuid(), Title = "Unpublished draft", IsPublished = false };
        foreach (var item in new[] { undated, past, draft }) store.Events.Add(item.Id, item);
        using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        var upcoming = await browser.GetStringAsync("/events");
        Assert.Contains(future.Title, upcoming); Assert.Contains(undated.Title, upcoming);
        Assert.DoesNotContain(past.Title, upcoming); Assert.DoesNotContain(draft.Title, upcoming);
        var history = await browser.GetStringAsync("/events?past=true");
        Assert.Contains(past.Title, history); Assert.DoesNotContain(undated.Title, history);
        var details = await browser.GetStringAsync("/events/" + past.Id);
        Assert.DoesNotContain("I'm interested", details);
        Assert.DoesNotContain("You can express interest", details);
    }

    [Fact]
    public async Task CheckInsRequireOwnInterestAndPreserveUnknownOutcomes()
    {
        var store = Sample(); var item = store.Events.Values.Single();
        using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        var user = store.Users.Values.Single();
        var path = "/events/" + item.Id + "/check-in";
        Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(path)).StatusCode);
        store.Interests[(user.Id, item.Id)] = new() { UserId = user.Id, EventId = item.Id, JoinedAt = DateTimeOffset.UtcNow };
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, path, "", new() { ["Contacted"] = "false" })).StatusCode);
        var saved = Assert.Single(store.CheckIns).Value;
        Assert.False(saved.Contacted); Assert.Null(saved.Agreed); Assert.Null(saved.AttendedTogether);
    }

    [Fact]
    public async Task EventWritesRequireAntiforgeryAndAnonymousUsersCannotReadProfiles()
    {
        var store = Sample(); using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser();
        foreach (var path in new[] { "/events", "/profile", "/people/" + Guid.NewGuid() })
            Assert.Equal("/login", (await browser.GetAsync(path)).Headers.Location!.OriginalString);
        await LoginFlowTests.CompleteLogin(factory, browser);
        Assert.Equal(HttpStatusCode.BadRequest, (await browser.PostAsync("/profile", new FormUrlEncodedContent([]))).StatusCode);
        Assert.Empty(store.Interests);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SignOutAllAndDeletionInvalidateOtherBrowser(bool delete)
    {
        var store = Sample(); using var factory = new LoginWebFactory { EventStore = store };
        using var a = factory.Browser(); using var b = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, a); await LoginFlowTests.CompleteLogin(factory, b);
        var user = store.Users.Values.Single();
        async Task<HttpResponseMessage> AccountAction(string handler, string confirmation = "") =>
            await a.PostAsync("/account?handler=" + handler, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["confirmation"] = confirmation,
                ["__RequestVerificationToken"] = await LoginFlowTests.AntiforgeryToken(a, "/profile")
            }));
        if (delete)
        {
            var failed = await AccountAction("Delete", "wrong");
            Assert.Equal("/profile#account", failed.Headers.Location?.OriginalString);
            Assert.Contains("Type DELETE to confirm account deletion", await a.GetStringAsync("/profile"));
            Assert.Single(store.Users);
            await AccountAction("Delete", "DELETE"); Assert.Empty(store.Users);
        }
        else { await AccountAction("Revoke"); Assert.Equal(1, user.SessionVersion); }
        Assert.Equal("/login", (await b.GetAsync("/account")).Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task DatabaseOutageDoesNotLookLikeSuccessAndHealthDoesNotQueryDatabase()
    {
        var store = Sample(); using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        store.Unavailable = true;
        var response = await browser.GetAsync("/events");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("not confirmed", await response.Content.ReadAsStringAsync());
        Assert.Equal("healthy", await browser.GetStringAsync("/healthz"));
    }

    [Fact]
    public async Task RememberedCookieSurvivesHostRestartUsingEncryptedDatabaseKeys()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest("CN=KSEMatch integration only", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        var dbFactory = new PooledDbContextFactory<KseMatchDbContext>(new DbContextOptionsBuilder<KseMatchDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString(), new InMemoryDatabaseRoot()).Options);
        var repository = new DatabaseKeyRepository(dbFactory); var store = Sample(); string cookie; string csrfCookie; string csrfToken;
        using (var first = new LoginWebFactory { EventStore = store, KeyRepository = repository, KeyCertificate = cert })
        using (var browser = first.Browser())
        {
            var initial = await browser.GetAsync("/login");
            csrfCookie = initial.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-KSEMatch.Antiforgery=")).Split(';')[0];
            var callback = await LoginFlowTests.CompleteLogin(first, browser, remember: true, savedSlack: "U012ABCDEF");
            var header = callback.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-KSEMatch.Session="));
            Assert.Contains("expires=", header, StringComparison.OrdinalIgnoreCase); cookie = header.Split(';')[0];
            csrfToken = LoginFlowTests.ReadRequestToken(await browser.GetStringAsync("/profile"));
        }
        using (var db = dbFactory.CreateDbContext())
        {
            var xml = Assert.Single(db.ProtectionKeys).Xml;
            Assert.Contains("encryptedSecret", xml); Assert.DoesNotContain("<masterKey", xml);
        }
        var encryptedPem = rsa.ExportEncryptedPkcs8PrivateKeyPem("Restart-test-password-123",
            new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 200_000));
        using var reloadedCertificate = X509Certificate2.CreateFromEncryptedPem(cert.ExportCertificatePem(), encryptedPem, "Restart-test-password-123");
        using var second = new LoginWebFactory { EventStore = store, KeyRepository = repository, KeyCertificate = reloadedCertificate };
        using var resumed = second.Browser(); resumed.DefaultRequestHeaders.Add("Cookie", cookie + "; " + csrfCookie);
        Assert.Equal("/profile", (await resumed.GetAsync("/account")).Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await resumed.GetAsync("/profile")).StatusCode);
        var savedForm = await resumed.PostAsync("/profile", new FormUrlEncodedContent(new Dictionary<string, string>
        { ["DisplayName"] = "Survived restart", ["SlackMemberId"] = "U012ABCDEF", ["Publish"] = "true", ["__RequestVerificationToken"] = csrfToken }));
        Assert.Equal(HttpStatusCode.Redirect, savedForm.StatusCode);
        Assert.Equal("Survived restart", Assert.Single(store.Users.Values).DisplayName);
        second.Clock.Advance(TimeSpan.FromDays(6)); Assert.Equal(HttpStatusCode.OK, (await resumed.GetAsync("/profile")).StatusCode);
        second.Clock.Advance(TimeSpan.FromDays(2)); Assert.Equal("/login", (await resumed.GetAsync("/account")).Headers.Location!.OriginalString);
    }
}
