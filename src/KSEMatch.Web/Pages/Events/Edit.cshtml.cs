using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;

namespace KSEMatch.Web.Pages.Events;

public sealed class EditModel : EventPageModel
{
    [BindProperty] public Guid PostId { get; set; }
    [BindProperty] public int Revision { get; set; }
    [BindProperty] public string Title { get; set; } = "";
    [BindProperty] public string Description { get; set; } = "";
    [BindProperty] public EventCategory? Category { get; set; }
    [BindProperty] public string? Location { get; set; }
    [BindProperty] public string? SourceUrl { get; set; }
    [BindProperty] public bool DecideTime { get; set; } = true;
    [BindProperty] public DateOnly? StartDate { get; set; }
    [BindProperty] public string? StartTime { get; set; }
    [BindProperty] public DateOnly? EndDate { get; set; }
    [BindProperty] public string? EndTime { get; set; }
    [BindProperty] public bool JoinAsInterested { get; set; }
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
            Category = item.Category;
            Location = item.Location == "Decide together" ? "" : item.Location; SourceUrl = item.SourceUrl;
            var start = Local(item.StartsAt); var end = Local(item.EndsAt);
            StartDate = start is { } s ? DateOnly.FromDateTime(s) : null; StartTime = start?.ToString("HH:mm", CultureInfo.InvariantCulture);
            EndDate = end is { } e ? DateOnly.FromDateTime(e) : null; EndTime = end?.ToString("HH:mm", CultureInfo.InvariantCulture);
            DecideTime = item.StartsAt is null;
            JoinAsInterested = await Store.HasInterestAsync(ActorId, item.Id, true, ct);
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
        if (DecideTime)
            foreach (var field in new[] { nameof(StartDate), nameof(StartTime), nameof(EndDate), nameof(EndTime) }) ModelState.Remove(field);
        DateTimeOffset? start = null, end = null;
        if (!DecideTime)
        {
            start = ReadScheduleTime(StartDate, StartTime, nameof(StartDate), nameof(StartTime), "start");
            if (ModelState[nameof(EndDate)]?.Errors.Count > 0 || EndDate is not null || !string.IsNullOrWhiteSpace(EndTime))
                end = ReadScheduleTime(EndDate, EndTime, nameof(EndDate), nameof(EndTime), "end");
        }
        if (!ModelState.IsValid) { Error = "Check the highlighted fields."; return Page(); }
        if (Poster is { Length: 0 } || Poster?.Length > IPosterProcessor.MaximumUploadBytes)
        { Error = "Choose a non-empty JPEG, PNG or WebP image up to 5 MB."; return Page(); }
        await using var input = Poster?.OpenReadStream();
        var result = await HttpContext.RequestServices.GetRequiredService<ICommunityPostService>().SaveAsync(ActorId, PostId,
            new(Title, Description, Location ?? "", start, end, SourceUrl ?? "", RemovePoster, Revision, JoinAsInterested, Category), input, ct);
        if (!result.Success) { Error = result.Error; return Page(); }
        TempData["Notice"] = Revision == 0 ? "Your plan is published. People can express interest and contact you." : "Your plan was updated.";
        return RedirectToPage("/Events/Details", new { id = PostId });
    }
    private static DateTime? Local(DateTimeOffset? value) => value is { } time ? TimeZoneInfo.ConvertTime(time, CommunityTime.Kyiv).DateTime : null;
    private DateTimeOffset? ReadScheduleTime(DateOnly? date, string? text, string dateField, string timeField, string label)
    {
        if (date is null)
        {
            ModelState[dateField]?.Errors.Clear();
            ModelState.AddModelError(dateField, $"Choose a valid {label} date.");
        }
        if (!TimeOnly.TryParseExact(text?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time))
        {
            ModelState.AddModelError(timeField, $"Enter the {label} time in 24-hour format, for example 18:30.");
            return null;
        }
        if (date is null) return null;
        var local = date.Value.ToDateTime(time);
        if (CommunityTime.Kyiv.IsInvalidTime(local) || CommunityTime.Kyiv.IsAmbiguousTime(local))
        {
            ModelState.AddModelError(timeField, "This Kyiv time is ambiguous or doesn’t exist. Choose another time.");
            return null;
        }
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, CommunityTime.Kyiv));
    }
}
