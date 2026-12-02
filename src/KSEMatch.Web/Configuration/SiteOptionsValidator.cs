using KSEMatch.Infrastructure.Configuration;
using Microsoft.Extensions.Options;

namespace KSEMatch.Web.Configuration;

public sealed class SiteOptionsValidator(IOptions<GoogleLoginOptions> google) : IValidateOptions<SiteOptions>
{
    public ValidateOptionsResult Validate(string? name, SiteOptions options)
    {
        var errors = new List<string>();
        if (!Uri.TryCreate(options.PublicOrigin, UriKind.Absolute, out var origin) || origin.Scheme != "https" ||
            origin.AbsolutePath != "/" || !string.IsNullOrEmpty(origin.Query) ||
            !string.IsNullOrEmpty(origin.Fragment) || !string.IsNullOrEmpty(origin.UserInfo))
            errors.Add("Set Site:PublicOrigin to the public HTTPS origin, with no path or query.");
        if (google.Value.IsConfigured && !System.Net.Mail.MailAddress.TryCreate(options.ContactEmail, out _))
            errors.Add("Set Site:ContactEmail to the project support address before enabling login.");
        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
