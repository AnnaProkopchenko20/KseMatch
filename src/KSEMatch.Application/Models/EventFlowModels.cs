namespace KSEMatch.Application.Models;

public sealed class UserAccount
{
    public Guid Id { get; set; }
    public string GoogleSubject { get; set; } = "";
    public string GoogleIssuer { get; set; } = "https://accounts.google.com";
    public string DisplayName { get; set; } = "";
    public string SlackMemberId { get; set; } = "";
    public string? SlackTeamId { get; set; }
    public string? VerifiedSlackMemberId { get; set; }
    public string? InterestNotificationEmail { get; set; }
    public bool IsPublished { get; set; }
    public bool IsDisabled { get; set; }
    public int SessionVersion { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? FirstLookingAt { get; set; }
    public DateTimeOffset? PublicationAcceptedAt { get; set; }
    public int TourVersion { get; set; }
}

public sealed class CommunityEvent
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public EventCategory? Category { get; set; }
    public string Description { get; set; } = "";
    public string Location { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string ImagePath { get; set; } = "";
    public DateTimeOffset? StartsAt { get; set; }
    public DateOnly? ScheduledDate { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public DateTimeOffset? OutcomeConfirmedEndedAt { get; set; }
    public bool IsPublished { get; set; }
    public bool IsCancelled { get; set; }
    public Guid? CreatorId { get; set; }
    public DateTimeOffset? CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public int Revision { get; set; }
}

public sealed class EventInterest
{
    public Guid UserId { get; set; }
    public Guid EventId { get; set; }
    public bool IsActive { get; set; }
    public DateTimeOffset JoinedAt { get; set; }
}

public sealed class EventCheckIn
{
    public Guid UserId { get; set; }
    public Guid EventId { get; set; }
    public bool Contacted { get; set; }
    public DateOnly? FirstContactDate { get; set; }
    public bool? Agreed { get; set; }
    public bool? AttendedTogether { get; set; }
    public bool? Helped { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public AttendanceOutcome? AttendanceOutcome { get; set; }
    public int? ExperienceRating { get; set; }
    public int? HelpfulnessRating { get; set; }
    public string? ImprovementComment { get; set; }
    public DateTimeOffset? FeedbackSubmittedAt { get; set; }
    public DateTimeOffset? FeedbackUpdatedAt { get; set; }
    public int FeedbackRevision { get; set; }
    public Guid? LastFeedbackRequestId { get; set; }
}

public enum AttendanceOutcome { DidNotAttend = 1, AttendedAlone = 2, WithKseMatchCompany = 3, WithOtherCompany = 4 }

public sealed class FeedbackPromptState
{
    public Guid UserId { get; set; }
    public Guid EventId { get; set; }
    public DateTimeOffset? SnoozedUntil { get; set; }
    public DateTimeOffset? DismissedAt { get; set; }
}

public sealed record FeedbackInput(bool? Contacted, DateOnly? FirstContactDate, bool? Agreed,
    AttendanceOutcome? AttendanceOutcome, int? ExperienceRating, int? HelpfulnessRating,
    string? ImprovementComment, int ExpectedRevision, Guid RequestId);
public enum FeedbackWriteStatus { Saved, Duplicate, Conflict }
public sealed record FeedbackWriteResult(FeedbackWriteStatus Status, int Revision);
public sealed record FeedbackResult(bool Success, bool Changed, int Revision, bool IsUpdate, string? Error = null)
{
    public static FeedbackResult Invalid(string error) => new(false, false, 0, false, error);
}

public sealed class UsageEvent
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? EventId { get; set; }
    public string Action { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
}

public sealed record PublicProfile(Guid Id, string DisplayName, string SlackMemberId);
public sealed record EventSummary(CommunityEvent Event, int InterestedCount, bool IsInterested);
public sealed record ProfileInput(string DisplayName, string SlackMemberId, bool Publish);
public sealed record CheckInInput(bool? Contacted, DateOnly? FirstContactDate, bool? Agreed,
    bool? AttendedTogether, bool? Helped);

public sealed record FlowResult(bool Success, string? Error = null)
{
    public static FlowResult Ok() => new(true);
    public static FlowResult Invalid(string message) => new(false, message);
}

public sealed record InterestChangeResult(bool Success, bool Changed, string? Error = null)
{
    public static InterestChangeResult Invalid(string message) => new(false, false, message);
}
