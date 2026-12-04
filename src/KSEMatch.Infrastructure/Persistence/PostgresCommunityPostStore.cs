using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using Microsoft.EntityFrameworkCore;

namespace KSEMatch.Infrastructure.Persistence;

public sealed class PostgresCommunityPostStore(KseMatchDbContext db) : ICommunityPostStore
{
    public async Task<PostWriteResult> SavePostAsync(CommunityEvent value, int expectedRevision, ProcessedPoster? poster, bool removePoster, CancellationToken ct = default, bool? creatorInterested = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (creatorInterested is not null)
            await PostgresEventFlowStore.LockInterestChangesAsync(db, value.Id, ct);
        var imagePath = poster is null ? "" : $"/events/{value.Id:D}/poster?v={value.Revision}";
        var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO ksematch."Events" ("Id", "CreatorId", "Title", "Description", "Category", "Location", "SourceUrl", "ImagePath", "StartsAt", "EndsAt",
                "IsPublished", "IsCancelled", "CreatedAt", "UpdatedAt", "Revision")
            SELECT {value.Id}, {value.CreatorId}, {value.Title}, {value.Description}, {(int?)value.Category}, {value.Location}, {value.SourceUrl}, {imagePath}, {value.StartsAt}, {value.EndsAt},
                true, false, {value.CreatedAt}, {value.UpdatedAt}, 1
            FROM ksematch."Users" u
            WHERE u."Id" = {value.CreatorId} AND u."IsPublished" AND NOT u."IsDisabled"
              AND ({expectedRevision} = 0 OR EXISTS (SELECT 1 FROM ksematch."Events" e WHERE e."Id" = {value.Id} AND e."CreatorId" = u."Id"))
            ON CONFLICT ("Id") DO UPDATE SET "Title" = EXCLUDED."Title", "Description" = EXCLUDED."Description", "Category" = EXCLUDED."Category", "Location" = EXCLUDED."Location",
              "SourceUrl" = EXCLUDED."SourceUrl", "StartsAt" = EXCLUDED."StartsAt", "EndsAt" = EXCLUDED."EndsAt", "UpdatedAt" = EXCLUDED."UpdatedAt",
              "Revision" = "Events"."Revision" + 1,
              "ImagePath" = CASE WHEN {poster != null} THEN EXCLUDED."ImagePath" WHEN {removePoster} THEN '' ELSE "Events"."ImagePath" END
            WHERE "Events"."CreatorId" = {value.CreatorId} AND "Events"."Revision" = {expectedRevision} AND NOT "Events"."IsCancelled"
              AND ("Events"."StartsAt" IS NULL OR "Events"."StartsAt" > {value.UpdatedAt})
              AND ("Events"."EndsAt" IS NULL OR "Events"."EndsAt" > {value.UpdatedAt})
              AND ("Events"."OutcomeConfirmedEndedAt" IS NULL OR "Events"."OutcomeConfirmedEndedAt" > {value.UpdatedAt})
            """, ct);
        if (changed == 0) { await tx.RollbackAsync(ct); return new(false); }
        if (poster is not null)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO ksematch."EventPosters" ("EventId", "Content", "ContentType", "Width", "Height")
                VALUES ({value.Id}, {poster.Content}, {poster.ContentType}, {poster.Width}, {poster.Height})
                ON CONFLICT ("EventId") DO UPDATE SET "Content" = EXCLUDED."Content", "ContentType" = EXCLUDED."ContentType", "Width" = EXCLUDED."Width", "Height" = EXCLUDED."Height"
                """, ct);
        else if (removePoster) await db.EventPosters.Where(x => x.EventId == value.Id).ExecuteDeleteAsync(ct);
        bool? interestChanged = null;
        if (creatorInterested is { } wantsToGo)
        {
            // The post, optional poster and author's explicit interest commit together.
            var interestWrites = wantsToGo
                ? await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO ksematch."Interests" ("UserId", "EventId", "IsActive", "JoinedAt")
                    VALUES ({value.CreatorId}, {value.Id}, true, {value.UpdatedAt})
                    ON CONFLICT ("UserId", "EventId") DO UPDATE SET "IsActive" = true WHERE NOT "Interests"."IsActive"
                    """, ct)
                : await db.Interests.Where(i => i.UserId == value.CreatorId && i.EventId == value.Id && i.IsActive)
                    .ExecuteUpdateAsync(s => s.SetProperty(i => i.IsActive, false), ct);
            if (interestWrites > 0)
            {
                if (wantsToGo)
                    await PostgresEventFlowStore.QueueFirstCompanionEmailAsync(db, value.CreatorId!.Value, value.Id, value.UpdatedAt!.Value, ct);
                interestChanged = wantsToGo;
                var action = wantsToGo ? "interest_joined" : "interest_withdrawn";
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO ksematch."UsageEvents" ("Id", "UserId", "EventId", "Action", "OccurredAt")
                    VALUES ({Guid.NewGuid()}, {value.CreatorId}, {value.Id}, {action}, {value.UpdatedAt})
                    """, ct);
            }
        }
        await tx.CommitAsync(ct); return new(true, interestChanged);
    }

    public async Task<bool> ActOnPostAsync(Guid actorId, Guid postId, PostAction action, int revision, DateTimeOffset now, CancellationToken ct = default)
    {
        var own = db.Events.Where(e => e.Id == postId && e.CreatorId == actorId && e.Revision == revision && !e.IsCancelled &&
            (e.EndsAt == null || e.EndsAt > now) &&
            (e.OutcomeConfirmedEndedAt == null || e.OutcomeConfirmedEndedAt > now) &&
            db.Users.Any(u => u.Id == actorId && !u.IsDisabled));
        var changed = action == PostAction.Cancel
            ? await own.ExecuteUpdateAsync(s => s.SetProperty(e => e.IsCancelled, true).SetProperty(e => e.UpdatedAt, now).SetProperty(e => e.Revision, e => e.Revision + 1), ct)
            : await own.Where(e => e.StartsAt == null || e.StartsAt <= now).ExecuteUpdateAsync(s => s.SetProperty(e => e.OutcomeConfirmedEndedAt, now)
                .SetProperty(e => e.UpdatedAt, now).SetProperty(e => e.Revision, e => e.Revision + 1), ct);
        return changed > 0;
    }
    public async Task<IReadOnlyList<CommunityEvent>> MyPostsAsync(Guid actorId, CancellationToken ct = default) =>
        await db.Events.AsNoTracking().Where(e => e.CreatorId == actorId).OrderByDescending(e => e.CreatedAt).ToListAsync(ct);
    public Task<EventPoster?> GetPosterAsync(Guid postId, CancellationToken ct = default) =>
        db.EventPosters.AsNoTracking().Where(p => p.EventId == postId && db.Events.Any(e => e.Id == postId && e.IsPublished &&
            db.Users.Any(u => u.Id == e.CreatorId && u.IsPublished && !u.IsDisabled))).SingleOrDefaultAsync(ct);
    public async Task SetTourSeenAsync(Guid actorId, CancellationToken ct = default) =>
        await db.Users.Where(u => u.Id == actorId && !u.IsDisabled && u.TourVersion < 1).ExecuteUpdateAsync(s => s.SetProperty(u => u.TourVersion, 1), ct);
}
