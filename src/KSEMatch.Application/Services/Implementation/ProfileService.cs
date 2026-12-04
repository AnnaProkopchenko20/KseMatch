using KSEMatch.Application.Models;
using KSEMatch.Application.Settings;

namespace KSEMatch.Application.Services.Implementation;

public sealed class ProfileService(IEventFlowStore store, EventFlowSettings settings, TimeProvider clock) : IProfileService
{
    public async Task<FlowResult> SaveAsync(Guid actorId, string displayName, bool publish, CancellationToken ct = default)
    {
        var user = await store.GetUserAsync(actorId, ct);
        if (user is null || user.IsDisabled) return FlowResult.Invalid("Please sign in again.");
        var name = displayName?.Trim() ?? "";
        var member = user.VerifiedSlackMemberId ?? user.SlackMemberId;
        if (name.Length is < 1 or > 80 || name.Any(char.IsControl))
            return FlowResult.Invalid("Enter a display name between 1 and 80 characters.");
        if (publish && !EventFlowSettings.ValidMemberId(member))
            return FlowResult.Invalid("Connect Slack before publishing your profile.");
        if (publish && !settings.SlackConfigured)
            return FlowResult.Invalid("The team is still configuring the KSE Slack workspace. Please try later.");
        await store.SaveProfileAsync(actorId, new(name, member, publish), clock.GetUtcNow(), ct);
        return FlowResult.Ok();
    }
}
