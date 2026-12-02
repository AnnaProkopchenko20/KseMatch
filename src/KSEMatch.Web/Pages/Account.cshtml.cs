using System.Security.Claims;
using KSEMatch.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace KSEMatch.Web.Pages;

[Authorize]
public sealed class AccountModel : PageModel
{
    public string Email => User.FindFirstValue("email") ?? "";
    public void OnGet() { }
    public async Task<IActionResult> OnPostSignOutAsync()
    {
        await HttpContext.SignOutAsync(AuthenticationDefaults.SessionScheme);
        return RedirectToPage("/Index");
    }
}
