using System.Text.RegularExpressions;

namespace KSEMatch.Application.Settings;

public sealed partial class EventFlowSettings
{
    public string SlackWorkspaceUrl { get; set; } = "";
    public string SlackWorkspaceId { get; set; } = "";

    public bool SlackConfigured => Uri.TryCreate(SlackWorkspaceUrl, UriKind.Absolute, out var uri) &&
        uri.Scheme == "https" && uri.Host.EndsWith(".slack.com", StringComparison.OrdinalIgnoreCase) &&
        uri.Host is not "app.slack.com" && uri.IsDefaultPort && uri.AbsolutePath == "/" &&
        string.IsNullOrEmpty(uri.UserInfo + uri.Query + uri.Fragment);

    public static bool ValidMemberId(string? value) => value is not null && MemberIdPattern().IsMatch(value);
    public static bool ValidWorkspaceId(string? value) => value is not null && WorkspaceIdPattern().IsMatch(value);

    public string? AppContactUrl(string? memberId) => SlackConfigured && ValidWorkspaceId(SlackWorkspaceId) && ValidMemberId(memberId)
        ? $"slack://user?team={SlackWorkspaceId}&id={memberId}" : null;

    public string? ProfileUrl(string? memberId)
    {
        if (!SlackConfigured || !ValidMemberId(memberId)) return null;
        var origin = new Uri(SlackWorkspaceUrl).GetLeftPart(UriPartial.Authority);
        return origin + (new Uri(origin).Host.EndsWith(".enterprise.slack.com", StringComparison.OrdinalIgnoreCase)
            ? "/user/@" : "/team/") + memberId;
    }

    [GeneratedRegex("^[UW][A-Z0-9]{8,31}$", RegexOptions.CultureInvariant)]
    private static partial Regex MemberIdPattern();
    [GeneratedRegex("^T[A-Z0-9]{8,31}$", RegexOptions.CultureInvariant)]
    private static partial Regex WorkspaceIdPattern();
}
