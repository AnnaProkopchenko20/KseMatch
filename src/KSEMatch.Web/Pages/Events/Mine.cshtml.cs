using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using KSEMatch.Application.Services.Implementation;
using Microsoft.AspNetCore.Mvc;

namespace KSEMatch.Web.Pages.Events;

public sealed class MineModel : EventPageModel
{
    public IReadOnlyList<CommunityEvent> Posts { get; private set; } = [];
    public string? Error { get; private set; }
    public bool Closed(CommunityEvent item) => item.IsCancelled || FeedbackService.HasRecordedEnd(item, Clock.GetUtcNow());
    public bool CanEdit(CommunityEvent item) => !Closed(item) && !(item.StartsAt <= Clock.GetUtcNow());
    public bool CanFinish(CommunityEvent item) => !Closed(item) && !(item.StartsAt > Clock.GetUtcNow());
    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        Posts = await HttpContext.RequestServices.GetRequiredService<ICommunityPostStore>().MyPostsAsync(ActorId, ct); return Page();
    }
    public Task<IActionResult> OnPostCancelAsync(Guid id, int revision, CancellationToken ct) => ActAsync(id, revision, PostAction.Cancel, ct);
    public Task<IActionResult> OnPostFinishAsync(Guid id, int revision, CancellationToken ct) => ActAsync(id, revision, PostAction.Finish, ct);
    private async Task<IActionResult> ActAsync(Guid id, int revision, PostAction action, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var result = await HttpContext.RequestServices.GetRequiredService<ICommunityPostService>().ActAsync(ActorId, id, action, revision, ct);
        if (!result.Success) { Error = result.Error; return await OnGetAsync(ct); }
        TempData["Notice"] = action == PostAction.Cancel ? "Plan cancelled. New interest is closed." : "Plan marked finished. Participants can give feedback now.";
        return RedirectToPage();
    }
}
