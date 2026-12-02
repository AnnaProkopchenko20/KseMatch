namespace KSEMatch.Application.Settings;

public sealed class KseAccessSettings
{
    public string AllowedEmailDomain { get; set; } = "kse.org.ua";
    public string AllowedHostedDomains { get; set; } = "kse.org.ua";

    public string[] GetAllowedHostedDomains() => AllowedHostedDomains.Split([',', ';', '\n', '\r'],
        StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}
