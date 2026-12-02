using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KSEMatch.Web.Pages;

[IgnoreAntiforgeryToken]
public sealed class ErrorModel : PageModel
{
    public string Heading { get; private set; } = "Something didn't go as planned.";
    public string Explanation { get; private set; } = "Please return to the home page and try again. If the problem continues, contact the project team.";
    public string RecoveryPage { get; private set; } = "/Index";
    public string RecoveryLabel { get; private set; } = "Back to home";

    public void OnGet(int? status) => SetMessage(status);
    public void OnPost(int? status) => SetMessage(status);

    private void SetMessage(int? status)
    {
        if (status == 400)
        {
            Heading = "Please refresh the form.";
            Explanation = "The request could not be accepted. Your form may have expired or been opened before the app restarted. Open a fresh sign-in page and try again.";
            RecoveryPage = "/Login";
            RecoveryLabel = "Back to sign in";
        }
        if (status == 404) Heading = "This page isn't here.";
        if (HttpContext.Features.Get<IExceptionHandlerFeature>() is not null)
            Response.StatusCode = StatusCodes.Status500InternalServerError;
    }
}
