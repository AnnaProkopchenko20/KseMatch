using KSEMatch.Application.Models;

namespace KSEMatch.Application.Services;

public interface IEventFlowService
{
    Task<InterestChangeResult> SetInterestAsync(Guid actorId, Guid eventId, bool interested, CancellationToken ct = default);
    Task<string?> ContactAsync(Guid actorId, Guid eventId, Guid personId, CancellationToken ct = default);
    Task<string?> ContactUrlAsync(Guid actorId, Guid eventId, Guid personId, CancellationToken ct = default);
}

public interface IProfileService
{
    Task<FlowResult> SaveAsync(Guid actorId, string displayName, bool publish, CancellationToken ct = default);
}

public interface ICheckInService
{
    Task<FlowResult> SaveAsync(Guid actorId, Guid eventId, CheckInInput input, CancellationToken ct = default);
}
