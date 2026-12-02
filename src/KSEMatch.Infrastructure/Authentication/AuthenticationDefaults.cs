namespace KSEMatch.Infrastructure.Authentication;

public static class AuthenticationDefaults
{
    public const string SessionScheme = "KseSession";
    public const string GoogleScheme = "Google";
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(1);
}
