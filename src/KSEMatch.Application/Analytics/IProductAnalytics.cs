namespace KSEMatch.Application.Analytics;

public interface IProductAnalytics
{
    // Best effort only. Analytics must not change the result of a use case.
    void Capture(ProductAnalyticsEvent value);
}

public enum ProductEvent
{
    LoginSucceeded, EventsOpened, EventOpened, ProfileSaved,
    InterestJoined, InterestWithdrawn, ContactAttempt, CheckInSaved, FeedbackSubmitted,
    PostPublished, PostUpdated, PostCancelled, PostFinished
}

// Deliberately no arbitrary properties, identity claims, URLs or free text.
public sealed record ProductAnalyticsEvent(ProductEvent Type, Guid ActorId, DateTimeOffset OccurredAt,
    Guid? EventId = null, bool? Published = null, bool? Past = null, CheckInAnswers? Answers = null, FinalFeedbackAnswers? Feedback = null);

public sealed record CheckInAnswers(bool Contacted, bool? Agreed, bool? AttendedTogether, bool? Helped);
public sealed record FinalFeedbackAnswers(Models.AttendanceOutcome Outcome, bool Contacted, bool? Agreed,
    int? ExperienceRating, int? HelpfulnessRating, int Revision, bool IsUpdate);

public static class ProductAnalytics
{
    public static string DistinctId(Guid actorId) => "ksematch:" + actorId.ToString("D");

    public static void TryCapture(this IProductAnalytics analytics, ProductAnalyticsEvent value)
    {
        // Infrastructure reports delivery errors. This guard also protects callers
        // from a replacement provider throwing after the transaction has committed.
        try { analytics.Capture(value); }
        catch (Exception) { /* Observability is never a business dependency. */ }
    }
}
