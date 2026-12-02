using KSEMatch.Application.Settings;
using Microsoft.Extensions.Options;

namespace KSEMatch.Infrastructure.Configuration;

public sealed class GoogleLoginOptionsValidator(IOptions<KseAccessSettings> access) : IValidateOptions<GoogleLoginOptions>
{
    public ValidateOptionsResult Validate(string? name, GoogleLoginOptions options)
    {
        if (!options.IsConfigured) return ValidateOptionsResult.Success;
        var rules = access.Value;
        return string.IsNullOrWhiteSpace(rules.AllowedEmailDomain) || rules.GetAllowedHostedDomains().Length == 0
            ? ValidateOptionsResult.Fail("Configure AllowedEmailDomain and AllowedHostedDomains before enabling login.")
            : ValidateOptionsResult.Success;
    }
}
