using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using KSEMatch.Application.Services.Implementation;

namespace KSEMatch.TestSupport;

// Test-only state for business rules and HTTP boundaries. PostgreSQL behaviour is tested separately.
public sealed class MemoryEventFlowStore : IEventFlowStore, ICommunityPostStore
{
    public Dictionary<Guid, UserAccount> Users { get; } = [];
    public Dictionary<Guid, CommunityEvent> Events { get; } = [];
    public Dictionary<(Guid, Guid), EventInterest> Interests { get; } = [];
    public Dictionary<(Guid, Guid), EventCheckIn> CheckIns { get; } = [];
    public Dictionary<(Guid, Guid), FeedbackPromptState> FeedbackPrompts { get; } = [];
    public List<UsageEvent> Usage { get; } = [];
    public Dictionary<Guid, DateTimeOffset> AnalyticsDeletionRequests { get; } = [];
    public Dictionary<Guid, EventPoster> Posters { get; } = [];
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
    public Task SetInterestNotificationEmailAsync(Guid id, string? email, CancellationToken ct = default)
    {
        Users[id].InterestNotificationEmail = email;
        return Task.CompletedTask;
    }
    public Task<bool> LinkSlackAsync(Guid userId, int sessionVersion, string team, string member, CancellationToken ct = default)
    {
        if (!Users.TryGetValue(userId, out var user) || user.IsDisabled || user.SessionVersion != sessionVersion ||
            (user.VerifiedSlackMemberId != null && (user.VerifiedSlackMemberId != member || user.SlackTeamId != team)) ||
            Users.Values.Any(x => x.Id != userId && x.SlackTeamId == team && x.VerifiedSlackMemberId == member)) return Task.FromResult(false);
        user.SlackTeamId = team; user.VerifiedSlackMemberId = user.SlackMemberId = member;
        return Task.FromResult(true);
    }
    public Task SaveProfileAsync(Guid id, ProfileInput input, DateTimeOffset now, CancellationToken ct = default)
    {
        var user = Users[id]; user.DisplayName = input.DisplayName; user.SlackMemberId = user.VerifiedSlackMemberId ?? input.SlackMemberId; user.IsPublished = input.Publish;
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
        foreach (var postId in Events.Values.Where(e => e.CreatorId == id).Select(e => e.Id).ToArray())
        {
            Events.Remove(postId); Posters.Remove(postId);
            foreach (var key in Interests.Keys.Where(k => k.Item2 == postId).ToArray()) Interests.Remove(key);
            foreach (var key in CheckIns.Keys.Where(k => k.Item2 == postId).ToArray()) CheckIns.Remove(key);
            foreach (var key in FeedbackPrompts.Keys.Where(k => k.Item2 == postId).ToArray()) FeedbackPrompts.Remove(key);
            Usage.RemoveAll(x => x.EventId == postId);
        }
        foreach (var key in Interests.Keys.Where(k => k.Item1 == id).ToArray()) Interests.Remove(key);
        foreach (var key in CheckIns.Keys.Where(k => k.Item1 == id).ToArray()) CheckIns.Remove(key);
        foreach (var key in FeedbackPrompts.Keys.Where(k => k.Item1 == id).ToArray()) FeedbackPrompts.Remove(key);
        Usage.RemoveAll(x => x.UserId == id); return Task.CompletedTask;
    }
    public Task<IReadOnlyList<EventSummary>> ListEventsAsync(Guid userId, bool past, DateTimeOffset now, CancellationToken ct = default,
        EventFilters? filters = null) =>
        Task.FromResult<IReadOnlyList<EventSummary>>(Events.Values.Where(x => x.IsPublished &&
            (x.CreatorId == null || (Users.TryGetValue(x.CreatorId.Value, out var host) && host.IsPublished && !host.IsDisabled)) && (past
                ? (x.OutcomeConfirmedEndedAt ?? x.EndsAt ?? x.StartsAt) <= now
                : (x.OutcomeConfirmedEndedAt ?? x.EndsAt ?? x.StartsAt) == null || (x.OutcomeConfirmedEndedAt ?? x.EndsAt ?? x.StartsAt) > now))
            .Where(x => filters?.Search is not { Length: > 0 } search || Contains(x.Title, search) || Contains(x.Description, search) || Contains(x.Location, search))
            .Where(x => filters?.Place is not { Length: > 0 } place || Contains(x.Location, place))
            .Where(x => filters?.Category is not { } category || x.Category == category)
            .Where(x => filters?.Person is not { Length: > 0 } person || Interests.Values.Any(i => i.EventId == x.Id && i.IsActive &&
                Users.TryGetValue(i.UserId, out var user) && user.IsPublished && !user.IsDisabled && Contains(user.DisplayName, person)))
            .OrderBy(x => x.StartsAt == null).ThenBy(x => x.StartsAt).ThenBy(x => x.Title).Select(x => new EventSummary(x, Interests.Values.Count(i => i.EventId == x.Id && i.IsActive && Users[i.UserId].IsPublished && !Users[i.UserId].IsDisabled),
                Interests.GetValueOrDefault((userId, x.Id))?.IsActive == true)).ToArray());
    private static bool Contains(string value, string text) => value.Contains(text, StringComparison.OrdinalIgnoreCase);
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
    public async Task<bool> SaveCheckInAsync(EventCheckIn value, CancellationToken ct = default)
    {
        if (CheckIns.GetValueOrDefault((value.UserId, value.EventId))?.FeedbackSubmittedAt is not null) return false;
        CheckIns[(value.UserId, value.EventId)] = value;
        await RecordUsageAsync(value.UserId, value.EventId, "checkin_saved", value.UpdatedAt, ct);
        return true;
    }
    public Task<bool> IsFeedbackParticipantAsync(Guid userId, Guid eventId, CancellationToken ct = default) =>
        Task.FromResult(Interests.ContainsKey((userId, eventId)) || Usage.Any(x => x.UserId == userId && x.EventId == eventId && x.Action == "contact_attempt"));
    public Task<IReadOnlyList<CommunityEvent>> PendingFeedbackAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default)
    {
        CheckAvailable();
        return Task.FromResult<IReadOnlyList<CommunityEvent>>(Events.Values.Where(e => e.IsPublished && !e.IsCancelled &&
                FeedbackService.HasEnded(e, now) &&
            (Interests.ContainsKey((userId, e.Id)) || Usage.Any(u => u.UserId == userId && u.EventId == e.Id && u.Action == "contact_attempt")) &&
            CheckIns.GetValueOrDefault((userId, e.Id))?.FeedbackSubmittedAt is null &&
            !(FeedbackPrompts.TryGetValue((userId, e.Id), out var p) && (p.DismissedAt != null || p.SnoozedUntil > now)))
            .OrderByDescending(e => e.OutcomeConfirmedEndedAt ?? e.EndsAt ?? e.StartsAt).ThenBy(e => e.Id).ToArray());
    }
    public async Task<FeedbackWriteResult> SaveFeedbackAsync(EventCheckIn value, int expectedRevision, CancellationToken ct = default)
    {
        CheckAvailable();
        var previous = CheckIns.GetValueOrDefault((value.UserId, value.EventId));
        if (previous?.LastFeedbackRequestId == value.LastFeedbackRequestId)
            return new(FeedbackWriteStatus.Duplicate, previous!.FeedbackRevision);
        if ((previous?.FeedbackRevision ?? 0) != expectedRevision) return new(FeedbackWriteStatus.Conflict, previous?.FeedbackRevision ?? 0);
        value.FeedbackSubmittedAt = previous?.FeedbackSubmittedAt ?? value.FeedbackSubmittedAt;
        value.Helped = previous?.Helped;
        value.FeedbackRevision = expectedRevision + 1;
        CheckIns[(value.UserId, value.EventId)] = value;
        await RecordUsageAsync(value.UserId, value.EventId, "feedback_submitted", value.UpdatedAt, ct);
        return new(FeedbackWriteStatus.Saved, value.FeedbackRevision);
    }
    public Task SaveFeedbackPromptAsync(FeedbackPromptState value, CancellationToken ct = default)
    {
        CheckAvailable();
        value.DismissedAt = FeedbackPrompts.GetValueOrDefault((value.UserId, value.EventId))?.DismissedAt ?? value.DismissedAt;
        FeedbackPrompts[(value.UserId, value.EventId)] = value; return Task.CompletedTask;
    }
    public async Task<PostWriteResult> SavePostAsync(CommunityEvent value, int expectedRevision, ProcessedPoster? poster, bool removePoster, CancellationToken ct = default, bool? creatorInterested = null)
    {
        CheckAvailable();
        var previous = Events.GetValueOrDefault(value.Id);
        if (previous is not null && (previous.CreatorId != value.CreatorId || previous.Revision != expectedRevision)) return new(false);
        if (previous is null && expectedRevision != 0) return new(false);
        value.ImagePath = poster is not null ? $"/events/{value.Id:D}/poster?v={value.Revision}" : removePoster ? "" : previous?.ImagePath ?? "";
        value.CreatedAt = previous?.CreatedAt ?? value.CreatedAt;
        Events[value.Id] = value;
        if (poster is not null) Posters[value.Id] = new() { EventId = value.Id, Content = poster.Content, ContentType = poster.ContentType, Width = poster.Width, Height = poster.Height };
        else if (removePoster) Posters.Remove(value.Id);
        bool? interestChanged = null;
        if (creatorInterested is { } wantsToGo && await SetInterestAsync(value.CreatorId!.Value, value.Id, wantsToGo, value.UpdatedAt!.Value, ct))
            interestChanged = wantsToGo;
        return new(true, interestChanged);
    }
    public Task<bool> ActOnPostAsync(Guid actorId, Guid postId, PostAction action, int revision, DateTimeOffset now, CancellationToken ct = default)
    {
        CheckAvailable(); var item = Events.GetValueOrDefault(postId);
        if (item?.CreatorId != actorId || item.Revision != revision || item.IsCancelled) return Task.FromResult(false);
        if (action == PostAction.Cancel) item.IsCancelled = true; else item.OutcomeConfirmedEndedAt = now;
        item.UpdatedAt = now; item.Revision++; return Task.FromResult(true);
    }
    public Task<IReadOnlyList<CommunityEvent>> MyPostsAsync(Guid actorId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<CommunityEvent>>(Events.Values.Where(e => e.CreatorId == actorId).OrderByDescending(e => e.CreatedAt).ToArray());
    public Task<EventPoster?> GetPosterAsync(Guid postId, CancellationToken ct = default) => Task.FromResult(
        Events.TryGetValue(postId, out var e) && e.IsPublished && e.CreatorId is { } owner && Users.TryGetValue(owner, out var u) && u.IsPublished && !u.IsDisabled
            ? Posters.GetValueOrDefault(postId) : null);
    public Task SetTourSeenAsync(Guid actorId, CancellationToken ct = default)
    { CheckAvailable(); if (Users.TryGetValue(actorId, out var u) && !u.IsDisabled) u.TourVersion = 1; return Task.CompletedTask; }
}

internal sealed class TestDatabaseException : System.Data.Common.DbException
{
    public TestDatabaseException() : base("Simulated database outage.") { }
}
