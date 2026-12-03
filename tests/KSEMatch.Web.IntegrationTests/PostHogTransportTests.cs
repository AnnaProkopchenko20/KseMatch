using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using KSEMatch.Application.Analytics;
using KSEMatch.Infrastructure.Analytics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PostHog;
using KSEMatch.TestSupport;
using System.IO.Compression;

namespace KSEMatch.Web.IntegrationTests;

public sealed class PostHogTransportTests
{
    [Fact]
    public async Task EnabledWebPipelineSendsSignInAndPageEventsThroughTheRealSdk()
    {
        var handler = new RecordingHandler();
        using var factory = new LoginWebFactory { EventStore = new MemoryEventFlowStore(), AnalyticsTransport = handler };
        factory.ConfigurationOverrides["Analytics:Enabled"] = "true";
        factory.ConfigurationOverrides["PostHog:ProjectToken"] = "phc_test_only";
        factory.ConfigurationOverrides["PostHog:HostUrl"] = "https://eu.i.posthog.com";
        using var browser = factory.Browser();
        await LoginFlowTests.CompleteLogin(factory, browser);
        await browser.GetStringAsync("/events");
        await factory.Services.GetRequiredService<IPostHogClient>().FlushAsync();
        var events = handler.Requests.SelectMany(r =>
        {
            using var doc = JsonDocument.Parse(r.Body);
            return doc.RootElement.GetProperty("batch").EnumerateArray()
                .Select(e => e.GetProperty("event").GetString()).ToArray();
        }).ToArray();
        Assert.Single(events, e => e == "login_succeeded");
        Assert.Single(events, e => e == "events_opened");
        Assert.All(handler.Requests, r => Assert.DoesNotContain(factory.Email, r.Body));
    }

    [Fact]
    public async Task RealSdkSendsOnlyApprovedPropertiesToTheConfiguredRegion()
    {
        var handler = new RecordingHandler();
        var actor = Guid.NewGuid(); var eventId = Guid.NewGuid();
        var builder = Builder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Analytics:TestUserIds:0"] = actor.ToString(),
            ["PostHog:SuperProperties:email"] = "private@kse.org.ua",
            ["PostHog:SuperProperties:$current_url"] = "https://example.com/signin-google?code=private",
            ["PostHog:SuperProperties:comment"] = "Private feedback",
            ["PostHog:SuperProperties:$ip"] = "192.0.2.1"
        });
        builder.AddProductAnalytics();
        // Deliberately inject unsafe SDK enrichment AFTER registration to test
        // the final BeforeSend boundary, not merely our envelope construction.
        builder.Services.PostConfigure<PostHogOptions>(o =>
        {
            o.EnableCompression = false;
            o.SuperProperties["email"] = "private@kse.org.ua";
            o.SuperProperties["comment"] = "Private feedback";
            o.SuperProperties["$current_url"] = "https://example.com/signin-google?code=private";
            o.SuperProperties["$ip"] = "192.0.2.1";
        });
        builder.Services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => handler));
        using var host = builder.Build(); await host.StartAsync();
        using var scope = host.Services.CreateScope();
        var analytics = scope.ServiceProvider.GetRequiredService<IProductAnalytics>();
        var at = new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);
        analytics.Capture(new(ProductEvent.CheckInSaved, actor, at, eventId, Answers: new(false, null, null, false)));
        analytics.Capture(new(ProductEvent.FeedbackSubmitted, actor, at, eventId,
            Feedback: new(Application.Models.AttendanceOutcome.AttendedAlone, false, null, null, 2, 1, false)));
        await host.Services.GetRequiredService<IPostHogClient>().FlushAsync();
        var sent = Assert.Single(handler.Requests);
        Assert.Equal("eu.i.posthog.com", sent.Uri.Host);
        Assert.DoesNotContain("private", sent.Body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("192.0.2.1", sent.Body);
        using var json = JsonDocument.Parse(sent.Body);
        var batch = json.RootElement.GetProperty("batch").EnumerateArray().ToArray();
        Assert.Equal(2, batch.Length);
        var captured = Assert.Single(batch, e => e.GetProperty("event").GetString() == "checkin_saved");
        var final = Assert.Single(batch, e => e.GetProperty("event").GetString() == "feedback_submitted").GetProperty("properties");
        Assert.Equal("attended_alone", final.GetProperty("attendance_outcome").GetString());
        Assert.Equal(2, final.GetProperty("helpfulness_rating").GetInt32());
        Assert.Equal(1, final.GetProperty("feedback_revision").GetInt32());
        Assert.False(final.GetProperty("is_update").GetBoolean());
        Assert.False(final.TryGetProperty("experience_rating", out _));
        Assert.Equal("checkin_saved", captured.GetProperty("event").GetString());
        var properties = captured.GetProperty("properties");
        // The SDK's wire format may place distinct_id in properties rather than
        // at the top level; assert the real submitted representation below.
        var distinct = captured.TryGetProperty("distinct_id", out var distinctValue)
            ? distinctValue.GetString() : properties.GetProperty("distinct_id").GetString();
        Assert.Equal(ProductAnalytics.DistinctId(actor), distinct);
        Assert.Equal("production", properties.GetProperty("environment").GetString());
        Assert.True(properties.GetProperty("is_test").GetBoolean());
        Assert.True(properties.GetProperty("$geoip_disable").GetBoolean());
        Assert.False(properties.TryGetProperty("agreed", out _));
        Assert.False(properties.GetProperty("helped").GetBoolean());
        Assert.Equal(eventId.ToString(), properties.GetProperty("event_id").GetString());
        Assert.Equal(at, captured.GetProperty("timestamp").GetDateTimeOffset());
        Assert.True(scope.ServiceProvider.GetRequiredService<AnalyticsRequestState>().Queued);
        await host.StopAsync();
    }

    [Fact]
    public async Task TransportFailureIsBoundedAndDoesNotEscapeTheAnalyticsAdapter()
    {
        var builder = Builder(); builder.AddProductAnalytics();
        builder.Services.ConfigureHttpClientDefaults(http => http.ConfigurePrimaryHttpMessageHandler(() => new FailureHandler()));
        using var host = builder.Build(); await host.StartAsync();
        using var scope = host.Services.CreateScope();
        var exception = Record.Exception(() => scope.ServiceProvider.GetRequiredService<IProductAnalytics>()
            .Capture(new(ProductEvent.LoginSucceeded, Guid.NewGuid(), DateTimeOffset.UtcNow)));
        Assert.Null(exception);
        await host.Services.GetRequiredService<AnalyticsFlush>().FlushAsync().WaitAsync(TimeSpan.FromSeconds(5));
        await host.StopAsync();
    }

    [Theory]
    [InlineData("PostHog:ProjectToken", "")]
    [InlineData("PostHog:ProjectToken", "phx_wrong-key-type")]
    [InlineData("PostHog:HostUrl", "http://eu.i.posthog.com")]
    [InlineData("PostHog:HostUrl", "https://attacker.example")]
    public async Task ExplicitlyEnabledAnalyticsRejectsInvalidConfiguration(string key, string value)
    {
        var builder = Builder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { [key] = value });
        builder.AddProductAnalytics(); using var host = builder.Build();
        await Assert.ThrowsAnyAsync<Exception>(() => host.StartAsync());
    }

    private static HostApplicationBuilder Builder()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Production" });
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Analytics:Enabled"] = "true", ["PostHog:ProjectToken"] = "phc_test_only",
            ["PostHog:HostUrl"] = "https://eu.i.posthog.com"
        });
        builder.Services.AddSingleton(TimeProvider.System);
        return builder;
    }

    [Theory]
    [InlineData(ProductEvent.PostPublished, "post_published")]
    [InlineData(ProductEvent.PostUpdated, "post_updated")]
    [InlineData(ProductEvent.PostCancelled, "post_cancelled")]
    [InlineData(ProductEvent.PostFinished, "post_finished")]
    public void PostingPayloadHasOnlyIdentifiersAndStandardProperties(ProductEvent type, string name)
    {
        var id = Guid.NewGuid();
        var payload = PostHogProductAnalytics.CreatePayload(new(type, Guid.NewGuid(), DateTimeOffset.UtcNow, id), "Production", false);
        Assert.Equal(name, payload.Name); Assert.Equal(id.ToString(), payload.Properties["event_id"]);
        Assert.Equal(5, payload.Properties.Count);
        Assert.Throws<ArgumentException>(() => PostHogProductAnalytics.CreatePayload(new(type, Guid.NewGuid(), DateTimeOffset.UtcNow), "Production", false));
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public ConcurrentQueue<(Uri Uri, string Body)> Requests { get; } = new();
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string body;
            if (request.Content!.Headers.ContentEncoding.Contains("gzip"))
            {
                await using var encoded = await request.Content.ReadAsStreamAsync(cancellationToken);
                await using var gzip = new GZipStream(encoded, CompressionMode.Decompress);
                using var reader = new StreamReader(gzip);
                body = await reader.ReadToEndAsync(cancellationToken);
            }
            else body = await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Enqueue((request.RequestUri!, body));
            return new(HttpStatusCode.OK) { Content = new StringContent("{\"status\":1}", Encoding.UTF8, "application/json") };
        }
    }

    private sealed class FailureHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("Simulated provider failure.");
    }
}
