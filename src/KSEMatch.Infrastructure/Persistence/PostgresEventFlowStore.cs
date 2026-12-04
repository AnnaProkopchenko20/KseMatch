using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using Microsoft.EntityFrameworkCore;

namespace KSEMatch.Infrastructure.Persistence;

public sealed partial class PostgresEventFlowStore(KseMatchDbContext db) : IEventFlowStore
{
    public async Task<UserAccount> GetOrCreateUserAsync(string issuer, string subject, DateTimeOffset now, CancellationToken ct = default)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ksematch."Users" ("Id", "GoogleIssuer", "GoogleSubject", "DisplayName", "SlackMemberId", "IsPublished", "IsDisabled", "SessionVersion", "CreatedAt")
            VALUES ({Guid.NewGuid()}, {issuer}, {subject}, '', '', false, false, 0, {now})
            ON CONFLICT ("GoogleIssuer", "GoogleSubject") DO NOTHING
            """, ct);
        return await db.Users.AsNoTracking().SingleAsync(x => x.GoogleIssuer == issuer && x.GoogleSubject == subject, ct);
    }

    public Task<UserAccount?> GetUserAsync(Guid userId, CancellationToken ct = default) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == userId, ct);

    public Task SetInterestNotificationEmailAsync(Guid userId, string? email, CancellationToken ct = default) =>
        db.Users.Where(x => x.Id == userId && !x.IsDisabled)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.InterestNotificationEmail, email), ct);

    public async Task<bool> LinkSlackAsync(Guid userId, int sessionVersion, string team, string member, CancellationToken ct = default)
    {
        try
        {
            return await db.Users.Where(x => x.Id == userId && !x.IsDisabled && x.SessionVersion == sessionVersion &&
                (x.VerifiedSlackMemberId == null || (x.SlackTeamId == team && x.VerifiedSlackMemberId == member)))
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.SlackTeamId, team)
                    .SetProperty(x => x.VerifiedSlackMemberId, member).SetProperty(x => x.SlackMemberId, member), ct) == 1;
        }
        catch (Npgsql.PostgresException ex) when (ex.SqlState == Npgsql.PostgresErrorCodes.UniqueViolation &&
            ex.ConstraintName == "IX_Users_SlackTeamId_VerifiedSlackMemberId")
        {
            return false;
        }
    }

    public async Task SaveProfileAsync(Guid userId, ProfileInput input, DateTimeOffset now, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Users.Where(x => x.Id == userId).ExecuteUpdateAsync(s => s
            .SetProperty(x => x.DisplayName, input.DisplayName).SetProperty(x => x.SlackMemberId, x => x.VerifiedSlackMemberId ?? input.SlackMemberId)
            .SetProperty(x => x.IsPublished, input.Publish)
            .SetProperty(x => x.PublicationAcceptedAt, x => input.Publish ? x.PublicationAcceptedAt ?? now : null), ct);
        if (!input.Publish)
            await db.Interests.Where(x => x.UserId == userId).ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false), ct);
        await transaction.CommitAsync(ct);
    }

    public async Task RevokeSessionsAsync(Guid userId, CancellationToken ct = default) =>
        await db.Users.Where(x => x.Id == userId).ExecuteUpdateAsync(s => s.SetProperty(x => x.SessionVersion, x => x.SessionVersion + 1), ct);

    public Task DeleteUserAsync(Guid userId, CancellationToken ct = default) =>
        DeleteUserWithAnalyticsCleanupAsync(userId, DateTimeOffset.UtcNow, ct);

    public async Task DeleteUserWithAnalyticsCleanupAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        // Deliberately no FK: the cleanup request must survive the account cascade.
        // Queue even if tracking is currently disabled; it may have been enabled before.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ksematch."AnalyticsDeletionRequests" ("UserId", "RequestedAt")
            SELECT {userId}, {now} FROM ksematch."Users" WHERE "Id" = {userId}
            ON CONFLICT ("UserId") DO NOTHING
            """, ct);
        await db.Users.Where(x => x.Id == userId).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<EventSummary>> ListEventsAsync(Guid userId, bool past, DateTimeOffset now, CancellationToken ct = default,
        EventFilters? filters = null)
    {
        var events = db.Events.AsNoTracking().Where(e => e.IsPublished &&
            (e.CreatorId == null || db.Users.Any(u => u.Id == e.CreatorId && u.IsPublished && !u.IsDisabled)) && (past
                ? (e.OutcomeConfirmedEndedAt ?? e.EndsAt ?? e.StartsAt) <= now
                : (e.OutcomeConfirmedEndedAt ?? e.EndsAt ?? e.StartsAt) == null || (e.OutcomeConfirmedEndedAt ?? e.EndsAt ?? e.StartsAt) > now));
        if (filters?.Search is { Length: > 0 } search)
        {
            var pattern = LiteralContainsPattern(search);
            events = events.Where(e => EF.Functions.ILike(e.Title, pattern, "!") ||
                EF.Functions.ILike(e.Description, pattern, "!") || EF.Functions.ILike(e.Location, pattern, "!"));
        }
        if (filters?.Place is { Length: > 0 } place)
        {
            var pattern = LiteralContainsPattern(place);
            events = events.Where(e => EF.Functions.ILike(e.Location, pattern, "!"));
        }
        if (filters?.Category is { } category)
            events = events.Where(e => e.Category == category);
        if (filters?.Person is { Length: > 0 } person)
        {
            var pattern = LiteralContainsPattern(person);
            events = events.Where(e => db.Interests.Any(i => i.EventId == e.Id && i.IsActive &&
                db.Users.Any(u => u.Id == i.UserId && u.IsPublished && !u.IsDisabled &&
                    EF.Functions.ILike(u.DisplayName, pattern, "!"))));
        }
        return await events
            .OrderBy(e => e.StartsAt == null).ThenBy(e => e.StartsAt).ThenBy(e => e.Title).Select(e => new EventSummary(e,
                db.Interests.Count(i => i.EventId == e.Id && i.IsActive && db.Users.Any(u => u.Id == i.UserId && u.IsPublished && !u.IsDisabled)),
                db.Interests.Any(i => i.UserId == userId && i.EventId == e.Id && i.IsActive)))
            .ToListAsync(ct);
    }

    private static string LiteralContainsPattern(string text) =>
        "%" + text.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_") + "%";

    public Task<CommunityEvent?> GetEventAsync(Guid eventId, CancellationToken ct = default) =>
        db.Events.AsNoTracking().SingleOrDefaultAsync(x => x.Id == eventId, ct);

    public async Task<IReadOnlyList<PublicProfile>> InterestedPeopleAsync(Guid eventId, CancellationToken ct = default) =>
        await (from user in db.Users.AsNoTracking()
               join interest in db.Interests on user.Id equals interest.UserId
               where interest.EventId == eventId && interest.IsActive && user.IsPublished && !user.IsDisabled
               orderby user.DisplayName
               select new PublicProfile(user.Id, user.DisplayName, user.SlackMemberId)).ToListAsync(ct);

    public Task<bool> HasInterestAsync(Guid userId, Guid eventId, bool activeOnly, CancellationToken ct = default) =>
        db.Interests.AnyAsync(x => x.UserId == userId && x.EventId == eventId && (!activeOnly || x.IsActive), ct);

    public async Task<bool> SetInterestAsync(Guid userId, Guid eventId, bool active, DateTimeOffset now, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockInterestChangesAsync(db, eventId, ct);
        // PostgreSQL resolves concurrent clicks atomically. Unchanged requests produce no metric.
        var changed = active
            ? await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO ksematch."Interests" ("UserId", "EventId", "IsActive", "JoinedAt")
                SELECT {userId}, {eventId}, true, {now}
                FROM ksematch."Events" e, ksematch."Users" u
                WHERE e."Id" = {eventId} AND e."IsPublished" AND NOT e."IsCancelled"
                  AND (e."CreatorId" IS NULL OR EXISTS (SELECT 1 FROM ksematch."Users" host WHERE host."Id" = e."CreatorId" AND host."IsPublished" AND NOT host."IsDisabled"))
                  AND (e."StartsAt" IS NULL OR e."StartsAt" > {now})
                  AND (e."EndsAt" IS NULL OR e."EndsAt" > {now})
                  AND (e."OutcomeConfirmedEndedAt" IS NULL OR e."OutcomeConfirmedEndedAt" > {now})
                  AND u."Id" = {userId} AND u."IsPublished" AND NOT u."IsDisabled"
                ON CONFLICT ("UserId", "EventId") DO UPDATE SET "IsActive" = true
                WHERE NOT "Interests"."IsActive"
                """, ct)
            : await db.Interests.Where(x => x.UserId == userId && x.EventId == eventId && x.IsActive)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.IsActive, false), ct);
        if (changed > 0)
        {
            if (active) await QueueFirstCompanionEmailAsync(db, userId, eventId, now, ct);
            await RecordUsageAsync(userId, eventId, active ? "interest_joined" : "interest_withdrawn", now, ct);
        }
        await transaction.CommitAsync(ct);
        return changed > 0;
    }

    internal static Task LockInterestChangesAsync(KseMatchDbContext db, Guid eventId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({eventId.ToString()}, 0))", ct);

    internal static Task QueueFirstCompanionEmailAsync(KseMatchDbContext db, Guid joiningUser, Guid eventId,
        DateTimeOffset now, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            WITH active_people AS (
                SELECT u."Id", u."InterestNotificationEmail"
                FROM ksematch."Interests" i
                JOIN ksematch."Users" u ON u."Id" = i."UserId"
                WHERE i."EventId" = {eventId} AND i."IsActive" AND u."IsPublished" AND NOT u."IsDisabled"
            )
            INSERT INTO ksematch."EventInterestEmails" ("RecipientId", "EventId", "CreatedAt")
            SELECT p."Id", {eventId}, {now}
            FROM active_people p
            WHERE p."Id" <> {joiningUser} AND p."InterestNotificationEmail" IS NOT NULL
              AND (SELECT COUNT(*) FROM active_people) = 2
              AND EXISTS (SELECT 1 FROM active_people WHERE "Id" = {joiningUser})
            ON CONFLICT ("RecipientId", "EventId") DO NOTHING
            """, ct);

    public async Task RecordUsageAsync(Guid userId, Guid? eventId, string action, DateTimeOffset now, CancellationToken ct = default)
    {
        if (action is "events_opened" or "event_opened")
            await db.Users.Where(x => x.Id == userId && x.FirstLookingAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.FirstLookingAt, now), ct);
        db.UsageEvents.Add(new UsageEvent { Id = Guid.NewGuid(), UserId = userId, EventId = eventId, Action = action, OccurredAt = now });
        await db.SaveChangesAsync(ct);
    }

    public Task<EventCheckIn?> GetCheckInAsync(Guid userId, Guid eventId, CancellationToken ct = default) =>
        db.CheckIns.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == userId && x.EventId == eventId, ct);

    public async Task<bool> SaveCheckInAsync(EventCheckIn value, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ksematch."CheckIns" ("UserId", "EventId", "Contacted", "FirstContactDate", "Agreed", "AttendedTogether", "Helped", "UpdatedAt")
            VALUES ({value.UserId}, {value.EventId}, {value.Contacted}, {value.FirstContactDate}, {value.Agreed}, {value.AttendedTogether}, {value.Helped}, {value.UpdatedAt})
            ON CONFLICT ("UserId", "EventId") DO UPDATE SET "Contacted" = EXCLUDED."Contacted", "FirstContactDate" = EXCLUDED."FirstContactDate",
            "Agreed" = EXCLUDED."Agreed", "AttendedTogether" = EXCLUDED."AttendedTogether", "Helped" = EXCLUDED."Helped", "UpdatedAt" = EXCLUDED."UpdatedAt"
            WHERE "CheckIns"."FeedbackSubmittedAt" IS NULL
            """, ct);
        if (changed > 0) await RecordUsageAsync(value.UserId, value.EventId, "checkin_saved", value.UpdatedAt, ct);
        await transaction.CommitAsync(ct);
        return changed > 0;
    }
}
