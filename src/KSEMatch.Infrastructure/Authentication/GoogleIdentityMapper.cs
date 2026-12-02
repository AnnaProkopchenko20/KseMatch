using System.Security.Claims;
using KSEMatch.Application.Models;

namespace KSEMatch.Infrastructure.Authentication;

internal static class GoogleIdentityMapper
{
    public static ExternalIdentityModel Map(ClaimsPrincipal? principal) => new(
        principal?.FindFirstValue("sub"),
        principal?.FindFirstValue("email"),
        bool.TryParse(principal?.FindFirstValue("email_verified"), out var verified) && verified,
        principal?.FindFirstValue("hd"));
}
