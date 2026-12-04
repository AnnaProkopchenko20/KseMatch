using System.Net;
using KSEMatch.Application.Models;
using KSEMatch.TestSupport;

namespace KSEMatch.Web.IntegrationTests;

public sealed class ParticipationAndCheckInTests
{
    private static async Task<HttpResponseMessage> Post(HttpClient browser, string path, Dictionary<string, string> values)
    {
        values["__RequestVerificationToken"] = await LoginFlowTests.AntiforgeryToken(browser, path);
        return await browser.PostAsync(path, new FormUrlEncodedContent(values));
    }
    private static async Task Publish(HttpClient browser) => Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, "/profile", new()
        { ["DisplayName"] = "Poster", ["Publish"] = "true" })).StatusCode);
    private static Dictionary<string, string> Plan(Guid id, bool interested) => new()
    {
        ["PostId"] = id.ToString(), ["Revision"] = "0", ["Title"] = "A shared announcement", ["Description"] = "A concert to consider",
        ["DecideTime"] = "true", ["JoinAsInterested"] = interested.ToString()
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreatorParticipationIsExplicitAndControlsFeedbackEligibility(bool interested)
    {
        var store = new MemoryEventFlowStore(); using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser, savedSlack: "U012ABCDEF"); await Publish(browser);
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, "/events/new", Plan(id, interested))).StatusCode);
        var actor = Assert.Single(store.Users.Values);
        Assert.Equal(interested, await store.HasInterestAsync(actor.Id, id, true));
        Assert.Equal(interested ? 1 : 0, (await store.InterestedPeopleAsync(id)).Count);
        var edit = await browser.GetStringAsync($"/events/edit/{id}");
        var field = System.Text.RegularExpressions.Regex.Match(edit, "<input[^>]*id=\"JoinAsInterested\"[^>]*>").Value;
        Assert.Equal(interested, field.Contains("checked=", StringComparison.Ordinal));
        var values = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = await LoginFlowTests.AntiforgeryToken(browser, "/events/mine"),
            ["id"] = id.ToString(), ["revision"] = "1"
        };
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync("/events/mine?handler=Finish", new FormUrlEncodedContent(values))).StatusCode);
        Assert.Equal(interested ? HttpStatusCode.OK : HttpStatusCode.NotFound, (await browser.GetAsync($"/events/{id}/check-in")).StatusCode);
    }

    [Fact]
    public async Task YesToNoClearsHiddenContactValuesIncludingInvalidPostedDate()
    {
        var store = new MemoryEventFlowStore(); var id = Guid.NewGuid();
        store.Events[id] = new() { Id = id, Title = "Open plan", IsPublished = true };
        using var factory = new LoginWebFactory { EventStore = store }; using var browser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, browser); var actor = Assert.Single(store.Users.Values);
        store.Interests[(actor.Id, id)] = new() { UserId = actor.Id, EventId = id, IsActive = true };
        var path = $"/events/{id}/check-in";
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(factory.Clock.GetUtcNow(), CommunityTime.Kyiv).DateTime).ToString("yyyy-MM-dd");
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, path, new()
            { ["Contacted"] = "true", ["FirstContactDate"] = date, ["Agreed"] = "true" })).StatusCode);
        Assert.True(store.CheckIns[(actor.Id, id)].Agreed);
        Assert.Equal(HttpStatusCode.Redirect, (await Post(browser, path, new()
            { ["Contacted"] = "false", ["FirstContactDate"] = "stale-invalid-date", ["Agreed"] = "true" })).StatusCode);
        var saved = store.CheckIns[(actor.Id, id)];
        Assert.False(saved.Contacted); Assert.Null(saved.FirstContactDate); Assert.Null(saved.Agreed);
    }

    [Theory]
    [InlineData("18:30", true)]
    [InlineData("06:30 PM", false)]
    [InlineData("24:00", false)]
    public async Task PostingUsesExplicit24HourKyivTime(string time, bool valid)
    {
        var store = new MemoryEventFlowStore(); using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser, savedSlack: "U012ABCDEF"); await Publish(browser);
        var id = Guid.NewGuid(); var values = Plan(id, false); values["DecideTime"] = "false";
        values["StartDate"] = $"{factory.Clock.GetUtcNow().Year + 1}-01-15"; values["StartTime"] = time;
        var response = await Post(browser, "/events/new", values);
        Assert.Equal(valid ? HttpStatusCode.Redirect : HttpStatusCode.OK, response.StatusCode);
        if (valid)
        {
            Assert.Equal(16, store.Events[id].StartsAt!.Value.Hour); // January: Kyiv is UTC+2.
            Assert.Contains("18:30", await browser.GetStringAsync($"/events/{id}"));
        }
        else Assert.False(store.Events.ContainsKey(id));
    }
}
