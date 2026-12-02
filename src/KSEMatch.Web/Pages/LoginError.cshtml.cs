using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KSEMatch.Web.Pages;

public sealed class LoginErrorModel : PageModel
{
    public string Heading { get; private set; } = "We couldn't sign you in.";
    public string Explanation { get; private set; } = "Something interrupted sign-in. Please try again. If this keeps happening, contact the project team.";
    public void OnGet(string? reason)
    {
        (Heading, Explanation) = reason switch
        {
            "wrong-account" => ("Use your KSE Google account.", "This pilot requires a Google account managed by KSE with an @kse.org.ua email. Please try again and choose your corporate account."),
            "cancelled" => ("Sign-in was cancelled.", "You're still signed out. You can try again whenever you're ready."),
            "unavailable" => ("Sign-in isn't available yet.", "Please try again later. You can still read about KSEMatch on the home page."),
            _ => (Heading, Explanation)
        };
    }
}
