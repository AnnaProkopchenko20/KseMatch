using KSEMatch.Application.Models;

namespace KSEMatch.Application.Services;

public interface ICommunityPostService
{
    Task<PostResult> SaveAsync(Guid actorId, Guid postId, PostInput input, Stream? poster, CancellationToken ct = default);
    Task<PostResult> ActAsync(Guid actorId, Guid postId, PostAction action, int revision, CancellationToken ct = default);
}
public interface ICommunityPostStore
{
    Task<bool> SavePostAsync(CommunityEvent value, int expectedRevision, ProcessedPoster? poster, bool removePoster, CancellationToken ct = default);
    Task<bool> ActOnPostAsync(Guid actorId, Guid postId, PostAction action, int revision, DateTimeOffset now, CancellationToken ct = default);
    Task<IReadOnlyList<CommunityEvent>> MyPostsAsync(Guid actorId, CancellationToken ct = default);
    Task<EventPoster?> GetPosterAsync(Guid postId, CancellationToken ct = default);
    Task SetTourSeenAsync(Guid actorId, CancellationToken ct = default);
}
public interface IPosterProcessor
{
    const int MaximumUploadBytes = 5 * 1024 * 1024;
    const int MaximumStoredBytes = 2 * 1024 * 1024;
    Task<PosterResult> ProcessAsync(Stream input, CancellationToken ct = default);
}
