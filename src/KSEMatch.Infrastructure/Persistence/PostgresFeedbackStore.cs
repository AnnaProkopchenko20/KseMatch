using KSEMatch.Application.Models;
using Microsoft.EntityFrameworkCore;

namespace KSEMatch.Infrastructure.Persistence;

public sealed partial class PostgresEventFlowStore
{
    public async Task<bool> IsFeedbackParticipantAsync(Guid userId, Guid eventId, CancellationToken ct = default) =>
        await db.Interests.AnyAsync(x => x.UserId == userId && x.EventId == eventId, ct) ||
        await db.UsageEvents.AnyAsync(x => x.UserId == userId && x.EventId == eventId && x.Action == "contact_attempt", ct);

    public async Task<IReadOnlyList<CommunityEvent>> PendingFeedbackAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default)
    {
        var todayStart = CommunityTime.StartOfDayUtc(now);
        return await db.Events.AsNoTracking().Where(e => e.IsPublished && !e.IsCancelled &&
                (e.EndsAt <= now || e.OutcomeConfirmedEndedAt <= now || (e.EndsAt == null && e.StartsAt < todayStart)) &&
                (db.Interests.Any(i => i.UserId == userId && i.EventId == e.Id) ||
                 db.UsageEvents.Any(u => u.UserId == userId && u.EventId == e.Id && u.Action == "contact_attempt")) &&
                !db.CheckIns.Any(c => c.UserId == userId && c.EventId == e.Id && c.FeedbackSubmittedAt != null) &&
                !db.FeedbackPromptStates.Any(p => p.UserId == userId && p.EventId == e.Id &&
                    (p.DismissedAt != null || p.SnoozedUntil > now)))
            .OrderByDescending(e => e.OutcomeConfirmedEndedAt ?? e.EndsAt ?? e.StartsAt).ThenBy(e => e.Id).ToListAsync(ct);
    }

    public async Task<FeedbackWriteResult> SaveFeedbackAsync(EventCheckIn value, int expectedRevision, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var outcome = (int)value.AttendanceOutcome!.Value;
        var todayStart = CommunityTime.StartOfDayUtc(value.UpdatedAt);
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ksematch."CheckIns" ("UserId", "EventId", "Contacted", "FirstContactDate", "Agreed", "AttendedTogether", "Helped", "UpdatedAt",
              "AttendanceOutcome", "ExperienceRating", "HelpfulnessRating", "ImprovementComment", "FeedbackSubmittedAt", "FeedbackUpdatedAt", "FeedbackRevision", "LastFeedbackRequestId")
            SELECT {value.UserId}, {value.EventId}, {value.Contacted}, {value.FirstContactDate}, {value.Agreed}, {value.AttendedTogether}, NULL, {value.UpdatedAt},
              {outcome}, {value.ExperienceRating}, {value.HelpfulnessRating}, {value.ImprovementComment}, {value.FeedbackSubmittedAt}, {value.FeedbackUpdatedAt}, 1, {value.LastFeedbackRequestId}
            FROM ksematch."Users" u, ksematch."Events" e
            WHERE u."Id" = {value.UserId} AND NOT u."IsDisabled" AND e."Id" = {value.EventId} AND e."IsPublished" AND NOT e."IsCancelled"
              AND (e."EndsAt" <= {value.UpdatedAt} OR e."OutcomeConfirmedEndedAt" <= {value.UpdatedAt}
                   OR (e."EndsAt" IS NULL AND e."StartsAt" < {todayStart}))
              AND (EXISTS (SELECT 1 FROM ksematch."Interests" i WHERE i."UserId" = u."Id" AND i."EventId" = e."Id")
                   OR EXISTS (SELECT 1 FROM ksematch."UsageEvents" a WHERE a."UserId" = u."Id" AND a."EventId" = e."Id" AND a."Action" = 'contact_attempt'))
              AND ({expectedRevision} = 0 OR EXISTS (SELECT 1 FROM ksematch."CheckIns" c WHERE c."UserId" = u."Id" AND c."EventId" = e."Id"))
            ON CONFLICT ("UserId", "EventId") DO UPDATE SET
              "Contacted" = EXCLUDED."Contacted", "FirstContactDate" = EXCLUDED."FirstContactDate", "Agreed" = EXCLUDED."Agreed",
              "AttendedTogether" = EXCLUDED."AttendedTogether", "UpdatedAt" = EXCLUDED."UpdatedAt", "AttendanceOutcome" = EXCLUDED."AttendanceOutcome",
              "ExperienceRating" = EXCLUDED."ExperienceRating", "HelpfulnessRating" = EXCLUDED."HelpfulnessRating", "ImprovementComment" = EXCLUDED."ImprovementComment",
              "FeedbackSubmittedAt" = COALESCE("CheckIns"."FeedbackSubmittedAt", EXCLUDED."FeedbackSubmittedAt"),
              "FeedbackUpdatedAt" = EXCLUDED."FeedbackUpdatedAt", "FeedbackRevision" = "CheckIns"."FeedbackRevision" + 1,
              "LastFeedbackRequestId" = EXCLUDED."LastFeedbackRequestId"
            WHERE "CheckIns"."FeedbackRevision" = {expectedRevision}
              AND "CheckIns"."LastFeedbackRequestId" IS DISTINCT FROM EXCLUDED."LastFeedbackRequestId"
            """, ct);
        var saved = await GetCheckInAsync(value.UserId, value.EventId, ct);
        if (changed > 0) await RecordUsageAsync(value.UserId, value.EventId, "feedback_submitted", value.UpdatedAt, ct);
        await transaction.CommitAsync(ct);
        return new(changed > 0 ? FeedbackWriteStatus.Saved : saved?.LastFeedbackRequestId == value.LastFeedbackRequestId
            ? FeedbackWriteStatus.Duplicate : FeedbackWriteStatus.Conflict, saved?.FeedbackRevision ?? 0);
    }

    public async Task SaveFeedbackPromptAsync(FeedbackPromptState value, CancellationToken ct = default) =>
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ksematch."FeedbackPromptStates" ("UserId", "EventId", "SnoozedUntil", "DismissedAt")
            VALUES ({value.UserId}, {value.EventId}, {value.SnoozedUntil}, {value.DismissedAt})
            ON CONFLICT ("UserId", "EventId") DO UPDATE SET "SnoozedUntil" = EXCLUDED."SnoozedUntil",
              "DismissedAt" = COALESCE("FeedbackPromptStates"."DismissedAt", EXCLUDED."DismissedAt")
            """, ct);
}
