using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace KSEMatch.Web.Pages.Events;

public sealed class EditModel : EventPageModel
{
    [BindProperty] public Guid PostId { get; set; }
    [BindProperty] public int Revision { get; set; }
    [BindProperty] public string Title { get; set; } = "";
    [BindProperty] public string Description { get; set; } = "";
    [BindProperty] public string? Location { get; set; }
    [BindProperty] public string? SourceUrl { get; set; }
    [BindProperty] public bool DecideTime { get; set; } = true;
    [BindProperty] public DateTime? StartLocal { get; set; }
    [BindProperty] public DateTime? EndLocal { get; set; }
    [BindProperty] public bool RemovePoster { get; set; }
    [BindProperty] public IFormFile? Poster { get; set; }
    public string CurrentPosterPath { get; private set; } = "";
    public string? Error { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid? id, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var actor = await Store.GetUserAsync(ActorId, ct);
        if (actor?.IsPublished != true) return RedirectToPage("/Profile", new { forPosting = true });
        if (id is { } postId)
        {
            var item = await Store.GetEventAsync(postId, ct);
            if (item?.CreatorId != ActorId) return NotFound();
            PostId = item.Id; Revision = item.Revision; Title = item.Title; Description = item.Description;
            Location = item.Location == "Decide together" ? "" : item.Location; SourceUrl = item.SourceUrl;
            StartLocal = Local(item.StartsAt); EndLocal = Local(item.EndsAt); DecideTime = item.StartsAt is null;
            CurrentPosterPath = item.ImagePath;
        }
        else PostId = Guid.NewGuid();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid? id, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        if (id is { } routeId && routeId != PostId) return BadRequest();
        var existing = await Store.GetEventAsync(PostId, ct);
        if (existing is not null)
        {
            if (existing.CreatorId != ActorId) return NotFound();
            CurrentPosterPath = existing.ImagePath;
        }
        if (DecideTime) { ModelState.Remove(nameof(StartLocal)); ModelState.Remove(nameof(EndLocal)); }
        if (!ModelState.IsValid) { Error = "Check the form fields and times."; return Page(); }
        if (!DecideTime && StartLocal is null) { Error = "Choose a start time or select Decide together."; return Page(); }
        DateTimeOffset? start = null, end = null;
        try { if (!DecideTime) { start = Utc(StartLocal); end = Utc(EndLocal); } }
        catch (ArgumentException) { Error = "That Kyiv clock time is ambiguous or does not exist. Choose another time."; return Page(); }
        if (Poster is { Length: 0 } || Poster?.Length > IPosterProcessor.MaximumUploadBytes)
        { Error = "Choose a non-empty JPEG, PNG or WebP image up to 5 MB."; return Page(); }
        await using var input = Poster?.OpenReadStream();
        var result = await HttpContext.RequestServices.GetRequiredService<ICommunityPostService>().SaveAsync(ActorId, PostId,
            new(Title, Description, Location ?? "", start, end, SourceUrl ?? "", RemovePoster, Revision), input, ct);
        if (!result.Success) { Error = result.Error; return Page(); }
        TempData["Notice"] = Revision == 0 ? "Your plan is published. People can express interest and contact you." : "Your plan was updated.";
        return RedirectToPage("/Events/Details", new { id = PostId });
    }
    private static DateTime? Local(DateTimeOffset? value) => value is { } time ? TimeZoneInfo.ConvertTime(time, CommunityTime.Kyiv).DateTime : null;
    private static DateTimeOffset? Utc(DateTime? value)
    {
        if (value is null) return null;
        var local = DateTime.SpecifyKind(value.Value, DateTimeKind.Unspecified);
        if (CommunityTime.Kyiv.IsInvalidTime(local) || CommunityTime.Kyiv.IsAmbiguousTime(local)) throw new ArgumentException();
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, CommunityTime.Kyiv));
    }
}
