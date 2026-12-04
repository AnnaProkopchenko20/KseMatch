using KSEMatch.Application.Models;
using KSEMatch.Application.Settings;

namespace KSEMatch.Application.Services.Implementation;

public sealed class CommunityPostService(IEventFlowStore events, ICommunityPostStore posts, IPosterProcessor images,
    EventFlowSettings settings, TimeProvider clock) : ICommunityPostService
{
    public async Task<PostResult> SaveAsync(Guid actorId, Guid postId, PostInput input, Stream? poster, CancellationToken ct = default)
    {
        var actor = await events.GetUserAsync(actorId, ct);
        if (actor is null || actor.IsDisabled) return PostResult.Invalid("Please sign in again.");
        if (!actor.IsPublished || settings.ProfileUrl(actor.SlackMemberId) is null)
            return PostResult.Invalid("Publish your name and Slack contact in My profile before posting, so people can reach you.");
        if (postId == Guid.Empty || input.ExpectedRevision < 0) return PostResult.Invalid("Refresh the form and try again.");
        var existing = await events.GetEventAsync(postId, ct);
        var now = clock.GetUtcNow();
        if (existing is not null)
        {
            if (existing.CreatorId != actorId) return PostResult.Invalid("You can edit only your own posts.");
            if (existing.Revision != input.ExpectedRevision) return PostResult.Invalid("This post changed in another tab. Reload before editing.");
            if (existing.IsCancelled || existing.StartsAt <= now || FeedbackService.HasEnded(existing, now))
                return PostResult.Invalid("This plan has started or closed. You can cancel it or mark it finished from My posts.");
        }
        else if (input.ExpectedRevision != 0) return PostResult.Invalid("This post is unavailable.");
        var title = input.Title?.Trim() ?? "";
        var description = input.Description?.Trim() ?? "";
        var location = input.Location?.Trim() ?? "";
        var source = input.SourceUrl?.Trim() ?? "";
        if (title.Length is < 3 or > 200 || title.Any(char.IsControl)) return PostResult.Invalid("Use a title between 3 and 200 characters.");
        if (description.Length is < 1 or > 4000) return PostResult.Invalid("Describe your plan in up to 4000 characters.");
        if (input.Category is { } category && !Enum.IsDefined(category)) return PostResult.Invalid("Choose an interest from the list.");
        if (location.Length > 300 || location.Any(char.IsControl)) return PostResult.Invalid("Keep the location within 300 characters.");
        if (source.Length > 2000 || (source.Length > 0 && (!Uri.TryCreate(source, UriKind.Absolute, out var link) || link.Scheme != "https" || !string.IsNullOrEmpty(link.UserInfo))))
            return PostResult.Invalid("Use a full HTTPS information or registration link, or leave it blank.");
        if (input.StartsAt <= now) return PostResult.Invalid("Choose a future start time, or select Decide together.");
        if (input.EndsAt is not null && (input.StartsAt is null || input.EndsAt < input.StartsAt))
            return PostResult.Invalid("An end time needs a start time and must not be earlier than it.");
        if (poster is not null && input.RemovePoster) return PostResult.Invalid("Choose either a replacement poster or Remove poster.");
        ProcessedPoster? processed = null;
        if (poster is not null)
        {
            var result = await images.ProcessAsync(poster, ct);
            if (result.Poster is null) return PostResult.Invalid(result.Error ?? "Choose a valid announcement image.");
            processed = result.Poster;
        }
        var saved = await posts.SavePostAsync(new()
        {
            Id = postId, CreatorId = actorId, Title = title, Description = description, Category = input.Category,
            Location = location.Length == 0 ? "Decide together" : location, SourceUrl = source,
            StartsAt = input.StartsAt?.ToUniversalTime(), EndsAt = input.EndsAt?.ToUniversalTime(), IsPublished = true,
            CreatedAt = existing?.CreatedAt ?? now, UpdatedAt = now, Revision = input.ExpectedRevision + 1
        }, input.ExpectedRevision, processed, input.RemovePoster, ct, input.Interested);
        return saved.Saved ? new(true, true, input.ExpectedRevision + 1, InterestChangedTo: saved.InterestChangedTo)
            : PostResult.Invalid("The post changed or your profile is no longer published. Reload and try again.");
    }

    public async Task<PostResult> ActAsync(Guid actorId, Guid postId, PostAction action, int revision, CancellationToken ct = default)
    {
        var actor = await events.GetUserAsync(actorId, ct);
        var item = await events.GetEventAsync(postId, ct);
        var now = clock.GetUtcNow();
        if (actor is null || actor.IsDisabled || item?.CreatorId != actorId || !Enum.IsDefined(action))
            return PostResult.Invalid("This post is unavailable.");
        if (item.Revision != revision) return PostResult.Invalid("This post changed in another tab. Reload before continuing.");
        if (item.IsCancelled || FeedbackService.HasRecordedEnd(item, now)) return PostResult.Invalid("This post is already closed.");
        if (action == PostAction.Finish && item.StartsAt > now)
            return PostResult.Invalid("A future event cannot be marked finished. Cancel it if it will not take place.");
        var changed = await posts.ActOnPostAsync(actorId, postId, action, revision, now, ct);
        return changed ? new(true, true, revision + 1) : PostResult.Invalid("The post changed. Reload before continuing.");
    }
}
