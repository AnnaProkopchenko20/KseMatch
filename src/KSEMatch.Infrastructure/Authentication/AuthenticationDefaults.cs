namespace KSEMatch.Infrastructure.Authentication;

public static class AuthenticationDefaults
{
    public const string SessionScheme = "KseSession";
    public const string GoogleScheme = "Google";
    public const string SlackScheme = "Slack";
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);
    public static readonly TimeSpan RememberedLifetime = TimeSpan.FromDays(7);
    public const string UserIdClaim = "ksematch_user";
    public const string SessionVersionClaim = "ksematch_session_version";
}
