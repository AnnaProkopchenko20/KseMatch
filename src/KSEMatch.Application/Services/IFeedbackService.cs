using KSEMatch.Application.Models;

namespace KSEMatch.Application.Services;

public interface IFeedbackService
{
    Task<FeedbackResult> SaveAsync(Guid actorId, Guid eventId, FeedbackInput input, CancellationToken ct = default);
    Task<FlowResult> SetPromptAsync(Guid actorId, Guid eventId, bool dismiss, CancellationToken ct = default);
    Task<IReadOnlyList<CommunityEvent>> PendingAsync(Guid actorId, CancellationToken ct = default);
}
