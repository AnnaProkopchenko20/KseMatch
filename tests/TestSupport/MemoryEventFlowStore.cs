using KSEMatch.Application.Models;
using KSEMatch.Application.Services;

namespace KSEMatch.TestSupport;

// Test-only state for business rules and HTTP boundaries. PostgreSQL behaviour is tested separately.
public sealed class MemoryEventFlowStore : IEventFlowStore
{
    public Dictionary<Guid, UserAccount> Users { get; } = [];
    public Dictionary<Guid, CommunityEvent> Events { get; } = [];
    public Dictionary<(Guid, Guid), EventInterest> Interests { get; } = [];
    public Dictionary<(Guid, Guid), EventCheckIn> CheckIns { get; } = [];
    public List<UsageEvent> Usage { get; } = [];
    public Dictionary<Guid, DateTimeOffset> AnalyticsDeletionRequests { get; } = [];
    public bool Unavailable { get; set; }
    private void CheckAvailable() { if (Unavailable) throw new TestDatabaseException(); }
    public Task<UserAccount> GetOrCreateUserAsync(string issuer, string subject, DateTimeOffset now, CancellationToken ct = default)
    {
        CheckAvailable();
        var user = Users.Values.SingleOrDefault(x => x.GoogleIssuer == issuer && x.GoogleSubject == subject);
        if (user is null) { user = new() { Id = Guid.NewGuid(), GoogleIssuer = issuer, GoogleSubject = subject, CreatedAt = now }; Users.Add(user.Id, user); }
        return Task.FromResult(user);
    }
    public Task<UserAccount?> GetUserAsync(Guid id, CancellationToken ct = default) { CheckAvailable(); return Task.FromResult(Users.GetValueOrDefault(id)); }
    public Task SaveProfileAsync(Guid id, ProfileInput input, DateTimeOffset now, CancellationToken ct = default)
    {
        var user = Users[id]; user.DisplayName = input.DisplayName; user.SlackMemberId = input.SlackMemberId; user.IsPublished = input.Publish;
        user.PublicationAcceptedAt = input.Publish ? user.PublicationAcceptedAt ?? now : null;
        if (!input.Publish) foreach (var entry in Interests.Values.Where(x => x.UserId == id)) entry.IsActive = false;
        return Task.CompletedTask;
    }
    public Task RevokeSessionsAsync(Guid id, CancellationToken ct = default) { Users[id].SessionVersion++; return Task.CompletedTask; }
    public Task DeleteUserAsync(Guid id, CancellationToken ct = default)
        => DeleteUserWithAnalyticsCleanupAsync(id, DateTimeOffset.UtcNow, ct);

    public Task DeleteUserWithAnalyticsCleanupAsync(Guid id, DateTimeOffset now, CancellationToken ct = default)
    {
        CheckAvailable();
        if (Users.ContainsKey(id)) AnalyticsDeletionRequests.TryAdd(id, now);
        Users.Remove(id);
        foreach (var key in Interests.Keys.Where(k => k.Item1 == id).ToArray()) Interests.Remove(key);
        foreach (var key in CheckIns.Keys.Where(k => k.Item1 == id).ToArray()) CheckIns.Remove(key);
        Usage.RemoveAll(x => x.UserId == id); return Task.CompletedTask;
    }
    public Task<IReadOnlyList<EventSummary>> ListEventsAsync(Guid userId, bool past, DateTimeOffset now, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<EventSummary>>(Events.Values.Where(x => x.IsPublished && (past
                ? (x.EndsAt ?? x.StartsAt) <= now
                : (x.EndsAt ?? x.StartsAt) == null || (x.EndsAt ?? x.StartsAt) > now))
            .OrderBy(x => x.StartsAt == null).ThenBy(x => x.StartsAt).ThenBy(x => x.Title).Select(x => new EventSummary(x, Interests.Values.Count(i => i.EventId == x.Id && i.IsActive && Users[i.UserId].IsPublished && !Users[i.UserId].IsDisabled),
                Interests.GetValueOrDefault((userId, x.Id))?.IsActive == true)).ToArray());
    public Task<CommunityEvent?> GetEventAsync(Guid id, CancellationToken ct = default) => Task.FromResult(Events.GetValueOrDefault(id));
    public Task<IReadOnlyList<PublicProfile>> InterestedPeopleAsync(Guid id, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<PublicProfile>>(Interests.Values.Where(x => x.EventId == id && x.IsActive)
            .Select(x => Users[x.UserId]).Where(x => x.IsPublished && !x.IsDisabled)
            .Select(x => new PublicProfile(x.Id, x.DisplayName, x.SlackMemberId)).ToArray());
    public Task<bool> HasInterestAsync(Guid user, Guid item, bool activeOnly, CancellationToken ct = default) =>
        Task.FromResult(Interests.TryGetValue((user, item), out var interest) && (!activeOnly || interest.IsActive));
    public async Task<bool> SetInterestAsync(Guid user, Guid item, bool active, DateTimeOffset now, CancellationToken ct = default)
    {
        var previous = Interests.GetValueOrDefault((user, item));
        if (previous?.IsActive == active || (previous is null && !active)) return false;
        Interests[(user, item)] = new() { UserId = user, EventId = item, IsActive = active, JoinedAt = previous?.JoinedAt ?? now };
        await RecordUsageAsync(user, item, active ? "interest_joined" : "interest_withdrawn", now, ct);
        return true;
    }
    public Task RecordUsageAsync(Guid user, Guid? item, string action, DateTimeOffset now, CancellationToken ct = default)
    {
        if (action is "events_opened" or "event_opened") Users[user].FirstLookingAt ??= now;
        Usage.Add(new() { Id = Guid.NewGuid(), UserId = user, EventId = item, Action = action, OccurredAt = now }); return Task.CompletedTask;
    }
    public Task<EventCheckIn?> GetCheckInAsync(Guid user, Guid item, CancellationToken ct = default) => Task.FromResult(CheckIns.GetValueOrDefault((user, item)));
    public async Task SaveCheckInAsync(EventCheckIn value, CancellationToken ct = default)
    { CheckIns[(value.UserId, value.EventId)] = value; await RecordUsageAsync(value.UserId, value.EventId, "checkin_saved", value.UpdatedAt, ct); }
}

internal sealed class TestDatabaseException : System.Data.Common.DbException
{
    public TestDatabaseException() : base("Simulated database outage.") { }
}
