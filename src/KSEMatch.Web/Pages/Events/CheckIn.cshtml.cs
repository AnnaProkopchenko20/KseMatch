using KSEMatch.Application.Models;
using KSEMatch.Application.Services;
using KSEMatch.Application.Services.Implementation;
using Microsoft.AspNetCore.Mvc;

namespace KSEMatch.Web.Pages.Events;

public sealed class CheckInModel : EventPageModel
{
    public CommunityEvent Event { get; private set; } = null!;
    public bool Ended => FeedbackService.HasEnded(Event, Clock.GetUtcNow());
    public bool FinalAvailable => FeedbackService.CanGiveFeedback(Event, Clock.GetUtcNow());
    public bool HasLegacyAttendance { get; private set; }
    [BindProperty] public bool? Contacted { get; set; }
    [BindProperty] public DateOnly? FirstContactDate { get; set; }
    [BindProperty] public bool? Agreed { get; set; }
    [BindProperty] public bool? AttendedTogether { get; set; }
    [BindProperty] public bool? Helped { get; set; }
    [BindProperty] public bool FinalFeedback { get; set; }
    [BindProperty] public AttendanceOutcome? Outcome { get; set; }
    [BindProperty] public int? ExperienceRating { get; set; }
    [BindProperty] public int? HelpfulnessRating { get; set; }
    [BindProperty] public string? ImprovementComment { get; set; }
    [BindProperty] public int Revision { get; set; }
    [BindProperty] public Guid RequestId { get; set; }
    public string? Error { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        if (await LoadAsync(id, ct) is { } unavailable) return unavailable;
        if (await Store.GetCheckInAsync(ActorId, id, ct) is { } saved)
        {
            Contacted = saved.Contacted; FirstContactDate = saved.FirstContactDate; Agreed = saved.Agreed;
            AttendedTogether = saved.AttendedTogether; Helped = saved.Helped; Outcome = saved.AttendanceOutcome;
            ExperienceRating = saved.ExperienceRating; HelpfulnessRating = saved.HelpfulnessRating;
            ImprovementComment = saved.ImprovementComment; Revision = saved.FeedbackRevision;
            HasLegacyAttendance = saved.AttendedTogether is not null && saved.AttendanceOutcome is null;
        }
        RequestId = Guid.NewGuid();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid id, CancellationToken ct)
    {
        if (await LoadAsync(id, ct) is { } unavailable) return unavailable;
        if (Event.IsCancelled) return BadRequest();
        if (Contacted == false)
        {
            FirstContactDate = null; Agreed = null;
            ModelState.Remove(nameof(FirstContactDate)); ModelState.Remove(nameof(Agreed));
        }
        if (!ModelState.IsValid) { Error = "Please check your answers and date."; return Page(); }
        if (FinalFeedback)
        {
            var feedback = await HttpContext.RequestServices.GetRequiredService<IFeedbackService>().SaveAsync(ActorId, id,
                new(Contacted, FirstContactDate, Agreed, Outcome, ExperienceRating, HelpfulnessRating, ImprovementComment, Revision, RequestId), ct);
            if (!feedback.Success) { Error = feedback.Error; return Page(); }
            TempData["Notice"] = "Feedback saved. Thank you! You can update it later from the event page.";
            return RedirectToPage("/Events/Index", new { past = true });
        }
        if (FinalAvailable) { Error = "The event has ended. Complete the feedback questions below."; return Page(); }
        var result = await HttpContext.RequestServices.GetRequiredService<ICheckInService>().SaveAsync(ActorId, id,
            new(Contacted, FirstContactDate, Agreed, AttendedTogether, Helped), ct);
        if (!result.Success) { Error = result.Error; return Page(); }
        TempData["Notice"] = "Your check-in was saved. Thank you! You can update it later.";
        return RedirectToPage("/Events/Index", new { past = Ended });
    }

    private async Task<IActionResult?> LoadAsync(Guid id, CancellationToken ct)
    {
        if (RequireDatabase() is { } unavailable) return unavailable;
        var item = await Store.GetEventAsync(id, ct);
        if (item is null || !item.IsPublished || !await Store.IsFeedbackParticipantAsync(ActorId, id, ct)) return NotFound();
        Event = item; return null;
    }
}
