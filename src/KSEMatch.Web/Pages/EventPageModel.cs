using System.Security.Claims;
using KSEMatch.Application.Services;
using KSEMatch.Infrastructure.Authentication;
using KSEMatch.Infrastructure.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;

namespace KSEMatch.Web.Pages;

[Authorize]
public abstract class EventPageModel : PageModel
{
    protected Guid ActorId => Guid.TryParse(User.FindFirstValue(AuthenticationDefaults.UserIdClaim), out var id) ? id : Guid.Empty;
    protected IEventFlowStore Store => HttpContext.RequestServices.GetRequiredService<IEventFlowStore>();
    protected TimeProvider Clock => HttpContext.RequestServices.GetRequiredService<TimeProvider>();
    protected IActionResult? RequireDatabase() =>
        HttpContext.RequestServices.GetRequiredService<IOptions<DatabaseSettings>>().Value.IsConfigured && ActorId != Guid.Empty
        ? null : new ObjectResult("Event features are not configured yet. Please return to your account page and try later.") { StatusCode = 503 };
}
