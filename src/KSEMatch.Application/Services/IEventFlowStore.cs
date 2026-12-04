using KSEMatch.Application.Models;

namespace KSEMatch.Application.Services;

// Operations required by this small use case, not a generic repository framework.
public interface IEventFlowStore
{
    Task<UserAccount> GetOrCreateUserAsync(string issuer, string subject, DateTimeOffset now, CancellationToken ct = default);
    Task<UserAccount?> GetUserAsync(Guid userId, CancellationToken ct = default);
    Task<UserAccount?> GetSlackUserAsync(string team, string member, CancellationToken ct = default);
    Task<UserAccount> GetOrCreateSlackUserAsync(string team, string member, DateTimeOffset now, CancellationToken ct = default);
    Task<bool> LinkSlackAsync(Guid userId, int sessionVersion, string team, string member, CancellationToken ct = default);
    Task SaveProfileAsync(Guid userId, ProfileInput input, DateTimeOffset now, CancellationToken ct = default);
    Task RevokeSessionsAsync(Guid userId, CancellationToken ct = default);
    Task DeleteUserAsync(Guid userId, CancellationToken ct = default);
    // Queue external cleanup and delete the local account in the same transaction.
    Task DeleteUserWithAnalyticsCleanupAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default);
    Task<IReadOnlyList<EventSummary>> ListEventsAsync(Guid userId, bool past, DateTimeOffset now, CancellationToken ct = default);
    Task<CommunityEvent?> GetEventAsync(Guid eventId, CancellationToken ct = default);
    Task<IReadOnlyList<PublicProfile>> InterestedPeopleAsync(Guid eventId, CancellationToken ct = default);
    Task<bool> HasInterestAsync(Guid userId, Guid eventId, bool activeOnly, CancellationToken ct = default);
    Task<bool> SetInterestAsync(Guid userId, Guid eventId, bool active, DateTimeOffset now, CancellationToken ct = default);
    Task RecordUsageAsync(Guid userId, Guid? eventId, string action, DateTimeOffset now, CancellationToken ct = default);
    Task<EventCheckIn?> GetCheckInAsync(Guid userId, Guid eventId, CancellationToken ct = default);
    Task<bool> SaveCheckInAsync(EventCheckIn checkIn, CancellationToken ct = default);
    Task<bool> IsFeedbackParticipantAsync(Guid userId, Guid eventId, CancellationToken ct = default);
    Task<IReadOnlyList<CommunityEvent>> PendingFeedbackAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default);
    Task<FeedbackWriteResult> SaveFeedbackAsync(EventCheckIn feedback, int expectedRevision, CancellationToken ct = default);
    Task SaveFeedbackPromptAsync(FeedbackPromptState state, CancellationToken ct = default);
}
