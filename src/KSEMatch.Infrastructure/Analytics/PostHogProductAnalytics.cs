using KSEMatch.Application.Analytics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PostHog;
using PostHog.Api;

namespace KSEMatch.Infrastructure.Analytics;

public sealed class NullProductAnalytics : IProductAnalytics
{
    public void Capture(ProductAnalyticsEvent value) { }
}

public sealed class AnalyticsRequestState
{
    public bool Queued { get; set; }
}

public sealed class PostHogProductAnalytics(IPostHogClient client, IOptions<AnalyticsSettings> settings,
    IHostEnvironment environment, AnalyticsRequestState request, AnalyticsDiagnostics diagnostics) : IProductAnalytics
{
    public void Capture(ProductAnalyticsEvent value)
    {
        if (!settings.Value.Enabled || value.ActorId == Guid.Empty) return;
        try
        {
            var payload = CreatePayload(value, environment.EnvironmentName,
                environment.IsDevelopment() || settings.Value.TestUserIds.Contains(value.ActorId));
            if (client.Capture(ProductAnalytics.DistinctId(value.ActorId), payload.Name,
                value.OccurredAt, payload.Properties, null)) request.Queued = true;
            else diagnostics.Warn();
        }
        catch (Exception) { diagnostics.Warn(); }
    }

    public static (string Name, Dictionary<string, object> Properties) CreatePayload(
        ProductAnalyticsEvent value, string environment, bool isTest)
    {
        var name = value.Type switch
        {
            ProductEvent.LoginSucceeded => "login_succeeded",
            ProductEvent.EventsOpened => "events_opened",
            ProductEvent.EventOpened => "event_opened",
            ProductEvent.ProfileSaved => "profile_saved",
            ProductEvent.InterestJoined => "interest_joined",
            ProductEvent.InterestWithdrawn => "interest_withdrawn",
            ProductEvent.ContactAttempt => "contact_attempt",
            ProductEvent.CheckInSaved => "checkin_saved",
            ProductEvent.FeedbackSubmitted => "feedback_submitted",
            ProductEvent.PostPublished => "post_published",
            ProductEvent.PostUpdated => "post_updated",
            ProductEvent.PostCancelled => "post_cancelled",
            ProductEvent.PostFinished => "post_finished",
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        };
        Dictionary<string, object> properties = new()
        {
            ["environment"] = environment.ToLowerInvariant(), ["is_test"] = isTest,
            ["schema_version"] = 1, ["$geoip_disable"] = true
        };
        if (value.Type is ProductEvent.EventOpened or ProductEvent.InterestJoined or ProductEvent.InterestWithdrawn or
            ProductEvent.ContactAttempt or ProductEvent.CheckInSaved or ProductEvent.FeedbackSubmitted or
            ProductEvent.PostPublished or ProductEvent.PostUpdated or ProductEvent.PostCancelled or ProductEvent.PostFinished)
            properties["event_id"] = value.EventId is { } id && id != Guid.Empty
                ? id.ToString("D") : throw new ArgumentException("An event ID is required.");
        if (value.Type == ProductEvent.LoginSucceeded) properties["provider"] = "google";
        if (value.Type == ProductEvent.EventsOpened) properties["list"] = value.Past == true ? "past" : "upcoming";
        if (value.Type == ProductEvent.ProfileSaved && value.Published is { } published) properties["published"] = published;
        if (value.Type == ProductEvent.CheckInSaved && value.Answers is { } answers)
        {
            properties["contacted"] = answers.Contacted;
            if (answers.Agreed is { } agreed) properties["agreed"] = agreed;
            if (answers.AttendedTogether is { } attended) properties["attended_together"] = attended;
            if (answers.Helped is { } helped) properties["helped"] = helped;
        }
        if (value.Type == ProductEvent.FeedbackSubmitted && value.Feedback is { } feedback)
        {
            properties["attendance_outcome"] = feedback.Outcome switch
            {
                Application.Models.AttendanceOutcome.DidNotAttend => "did_not_attend",
                Application.Models.AttendanceOutcome.AttendedAlone => "attended_alone",
                Application.Models.AttendanceOutcome.WithKseMatchCompany => "with_ksematch_company",
                Application.Models.AttendanceOutcome.WithOtherCompany => "with_other_company",
                _ => throw new ArgumentOutOfRangeException(nameof(value))
            };
            properties["contacted"] = feedback.Contacted;
            if (feedback.Agreed is { } agreed) properties["agreed"] = agreed;
            if (feedback.ExperienceRating is { } experience) properties["experience_rating"] = experience;
            if (feedback.HelpfulnessRating is { } helpfulness) properties["helpfulness_rating"] = helpfulness;
            properties["feedback_revision"] = feedback.Revision;
            properties["is_update"] = feedback.IsUpdate;
        }
        return (name, properties);
    }

    // Last boundary after SDK enrichment. Never forward request metadata or
    // arbitrary person properties even if another integration adds them later.
    public static CapturedEvent Scrub(CapturedEvent value)
    {
        foreach (var key in value.Properties.Keys.Where(k => !AllowedProperties.Contains(k)).ToArray())
            value.Properties.Remove(key);
        value.Properties["$geoip_disable"] = true;
        return value;
    }

    private static readonly HashSet<string> AllowedProperties = new(StringComparer.Ordinal)
    {
        "environment", "is_test", "schema_version", "event_id", "provider", "list", "published",
        "contacted", "agreed", "attended_together", "helped", "$geoip_disable", "$lib", "$lib_version",
        "attendance_outcome", "experience_rating", "helpfulness_rating", "feedback_revision", "is_update"
    };
}

public sealed class AnalyticsDiagnostics(ILogger<AnalyticsDiagnostics> logger, TimeProvider clock)
{
    private long lastWarning;
    public void Warn()
    {
        var now = clock.GetUtcNow().UtcTicks;
        var previous = Interlocked.Read(ref lastWarning);
        if (now - previous < TimeSpan.TicksPerMinute || Interlocked.CompareExchange(ref lastWarning, now, previous) != previous) return;
        // No exception/payload: transport exceptions can include sensitive values.
        try { logger.LogWarning("Product analytics delivery was unavailable; application operations are unaffected."); }
        catch (Exception) { /* A failing log sink must not become a business dependency either. */ }
    }
}
