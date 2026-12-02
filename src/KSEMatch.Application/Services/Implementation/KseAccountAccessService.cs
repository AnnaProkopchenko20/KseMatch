using KSEMatch.Application.Models;
using KSEMatch.Application.Settings;

namespace KSEMatch.Application.Services.Implementation;

public sealed class KseAccountAccessService(KseAccessSettings settings) : IAccountAccessService
{
    public AccountAccessResult Evaluate(ExternalIdentityModel identity)
    {
        if (string.IsNullOrWhiteSpace(identity.Subject) || !identity.EmailVerified)
            return AccountAccessResult.InvalidIdentity;

        var email = identity.Email;
        if (string.IsNullOrWhiteSpace(email) || email != email.Trim() ||
            email.Count(c => c == '@') != 1 || email.Any(char.IsWhiteSpace))
            return AccountAccessResult.WrongAccount;

        var separator = email.LastIndexOf('@');
        if (separator <= 0 || !string.Equals(email[(separator + 1)..], settings.AllowedEmailDomain,
                StringComparison.OrdinalIgnoreCase) ||
            !settings.GetAllowedHostedDomains().Contains(identity.HostedDomain, StringComparer.OrdinalIgnoreCase))
            return AccountAccessResult.WrongAccount;

        return AccountAccessResult.Allowed;
    }
}
