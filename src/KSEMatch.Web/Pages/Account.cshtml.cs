using System.Security.Claims;
using KSEMatch.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using KSEMatch.Application.Services;
using KSEMatch.Infrastructure.Configuration;
using Microsoft.Extensions.Options;

namespace KSEMatch.Web.Pages;

[Authorize]
public sealed class AccountModel : PageModel
{
    public bool EventsAvailable => HttpContext.RequestServices.GetRequiredService<IOptions<DatabaseSettings>>().Value.IsConfigured;
    public string? Error { get; private set; }
    public string Email => User.FindFirstValue("email") ?? "";
    public void OnGet() { }
    public async Task<IActionResult> OnPostSignOutAsync()
    {
        await HttpContext.SignOutAsync(AuthenticationDefaults.SessionScheme);
        return RedirectToPage("/Index");
    }

    public async Task<IActionResult> OnPostRevokeAsync(CancellationToken ct)
    {
        if (!EventsAvailable || !Guid.TryParse(User.FindFirstValue(AuthenticationDefaults.UserIdClaim), out var id)) return BadRequest();
        await HttpContext.RequestServices.GetRequiredService<IEventFlowStore>().RevokeSessionsAsync(id, ct);
        return await OnPostSignOutAsync();
    }

    public async Task<IActionResult> OnPostDeleteAsync(string confirmation, CancellationToken ct)
    {
        if (!EventsAvailable || !Guid.TryParse(User.FindFirstValue(AuthenticationDefaults.UserIdClaim), out var id)) return BadRequest();
        if (confirmation != "DELETE") { Error = "Type DELETE to confirm account deletion."; return Page(); }
        await HttpContext.RequestServices.GetRequiredService<IEventFlowStore>().DeleteUserWithAnalyticsCleanupAsync(
            id, HttpContext.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow(), ct);
        return await OnPostSignOutAsync();
    }
}
