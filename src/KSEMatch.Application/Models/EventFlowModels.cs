namespace KSEMatch.Application.Models;

public sealed class UserAccount
{
    public Guid Id { get; set; }
    public string GoogleSubject { get; set; } = "";
    public string GoogleIssuer { get; set; } = "https://accounts.google.com";
    public string DisplayName { get; set; } = "";
    public string SlackMemberId { get; set; } = "";
    public bool IsPublished { get; set; }
    public bool IsDisabled { get; set; }
    public int SessionVersion { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? FirstLookingAt { get; set; }
    public DateTimeOffset? PublicationAcceptedAt { get; set; }
}

public sealed class CommunityEvent
{
    public Guid Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Location { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string ImagePath { get; set; } = "";
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? EndsAt { get; set; }
    public bool IsPublished { get; set; }
    public bool IsCancelled { get; set; }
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
