using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using KSEMatch.Application.Models;
using KSEMatch.TestSupport;

namespace KSEMatch.Web.IntegrationTests;

public sealed class UnicodeTextTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UkrainianProfileAndMultipartEventSurviveSaveEditAndHtmlRendering(bool partCharsetHeader)
    {
        var store = new MemoryEventFlowStore(); using var factory = new LoginWebFactory { EventStore = store };
        using var browser = factory.Browser(); await LoginFlowTests.CompleteLogin(factory, browser);
        const string name = "Анна Їжакевич — Ґанна";
        var token = await LoginFlowTests.AntiforgeryToken(browser, "/profile");
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync("/profile", new FormUrlEncodedContent(new Dictionary<string,string>
            { ["__RequestVerificationToken"] = token, ["DisplayName"] = name, ["SlackMemberId"] = "U012ABCDEF", ["Publish"] = "true" }))).StatusCode);
        var actor = Assert.Single(store.Users.Values); Assert.Equal(name, actor.DisplayName);
        Assert.Contains(name, WebUtility.HtmlDecode(await browser.GetStringAsync("/profile")));
        var id = Guid.NewGuid();
        const string description = "Зустрінемось біля кав’ярні «Єдність».\nЇжа, ґрунтовні розмови та обійми 💙💛 <script>це текст</script>";
        const string location = "Київ, Оболонська набережна — біля входу";
        var title = "Прогулянка Києвом — шукаю компанію";
        for (var revision = 0; revision < 2; revision++)
        {
            var path = revision == 0 ? "/events/new" : $"/events/edit/{id}";
            var form = await browser.GetStringAsync(path); Assert.Contains("accept-charset=\"UTF-8\"", form);
            using var body = new MultipartFormDataContent();
            foreach (var (key, value) in new Dictionary<string,string>
            {
                ["__RequestVerificationToken"] = LoginFlowTests.ReadRequestToken(form), ["PostId"] = id.ToString(), ["Revision"] = revision.ToString(),
                ["Title"] = title, ["Description"] = description, ["Location"] = location, ["DecideTime"] = "true"
            })
            {
                var part = new StringContent(value, Encoding.UTF8);
                if (!partCharsetHeader) part.Headers.ContentType = null; // Browser multipart fields usually omit this header.
                body.Add(part, key);
            }
            Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync(path, body)).StatusCode);
            var saved = store.Events[id]; Assert.Equal(title, saved.Title); Assert.Equal(description, saved.Description); Assert.Equal(location, saved.Location);
            var response = await browser.GetAsync($"/events/{id}");
            Assert.Equal("utf-8", response.Content.Headers.ContentType!.CharSet, ignoreCase: true);
            var html = new UTF8Encoding(false, true).GetString(await response.Content.ReadAsByteArrayAsync());
            Assert.DoesNotContain("<script>це текст</script>", html);
            var decoded = WebUtility.HtmlDecode(html); Assert.Contains(title, decoded); Assert.Contains(description, decoded); Assert.Contains(location, decoded);
            Assert.Contains(title, WebUtility.HtmlDecode(await browser.GetStringAsync($"/events/edit/{id}")));
            title += " — оновлено";
        }
    }

    [Fact]
    public async Task UkrainianFeedbackCommentsSurviveSubmissionAndEditing()
    {
        var store = new MemoryEventFlowStore(); var item = new CommunityEvent { Id = Guid.NewGuid(), Title = "Українська подія", IsPublished = true,
            StartsAt = DateTimeOffset.UtcNow.AddHours(-3), EndsAt = DateTimeOffset.UtcNow.AddHours(-1) }; store.Events[item.Id] = item;
        using var factory = new LoginWebFactory { EventStore = store }; using var browser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, browser); var actor = Assert.Single(store.Users.Values);
        store.Interests[(actor.Id, item.Id)] = new() { UserId = actor.Id, EventId = item.Id };
        var path = $"/events/{item.Id}/check-in";
        foreach (var comment in new[] { "Не пішла — захворіла.\nНаступного разу хочу спробувати 💙", "Оновлення: дякую за можливість знайти компанію! Ї, Є, І, Ґ, ’, ʼ." })
        {
            var html = await browser.GetStringAsync(path); Assert.Contains("accept-charset=\"UTF-8\"", html);
            string Hidden(string field) => WebUtility.HtmlDecode(Regex.Match(html, "name=\""+field+"\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
            Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string,string>
            {
                ["__RequestVerificationToken"] = LoginFlowTests.ReadRequestToken(html), ["FinalFeedback"] = "true", ["Contacted"] = "false",
                ["Outcome"] = "1", ["Revision"] = Hidden("Revision"), ["RequestId"] = Hidden("RequestId"), ["ImprovementComment"] = comment
            }))).StatusCode);
            Assert.Equal(comment, store.CheckIns[(actor.Id, item.Id)].ImprovementComment);
            Assert.Contains(comment, WebUtility.HtmlDecode(await browser.GetStringAsync(path)));
        }
        Assert.Equal(2, store.CheckIns[(actor.Id, item.Id)].FeedbackRevision);
    }

    [Theory]
    [InlineData("Ї", 1000)]
    [InlineData("💙", 500)]
    [InlineData("漢", 1000)]
    public async Task FullLengthUnicodeFeedbackFitsTheTransportLimit(string unit, int repetitions)
    {
        var store = new MemoryEventFlowStore(); var item = new CommunityEvent { Id = Guid.NewGuid(), Title = "Unicode boundary", IsPublished = true,
            StartsAt = DateTimeOffset.UtcNow.AddHours(-3), EndsAt = DateTimeOffset.UtcNow.AddHours(-1) }; store.Events[item.Id] = item;
        using var factory = new LoginWebFactory { EventStore = store }; using var browser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, browser); var actor = Assert.Single(store.Users.Values);
        store.Interests[(actor.Id, item.Id)] = new() { UserId = actor.Id, EventId = item.Id };
        var path = $"/events/{item.Id}/check-in"; var html = await browser.GetStringAsync(path);
        string Hidden(string field) => WebUtility.HtmlDecode(Regex.Match(html, "name=\""+field+"\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
        var comment = string.Concat(Enumerable.Repeat(unit, repetitions)); Assert.Equal(1000, comment.Length);
        var result = await browser.PostAsync(path, new FormUrlEncodedContent(new Dictionary<string,string>
        {
            ["__RequestVerificationToken"] = LoginFlowTests.ReadRequestToken(html), ["FinalFeedback"] = "true", ["Contacted"] = "false",
            ["Outcome"] = "1", ["Revision"] = Hidden("Revision"), ["RequestId"] = Hidden("RequestId"), ["ImprovementComment"] = comment
        }));
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        Assert.Equal(comment, store.CheckIns[(actor.Id, item.Id)].ImprovementComment);
    }
}
