namespace KSEMatch.Application.Models;

public static class CommunityTime
{
    public static TimeZoneInfo Kyiv { get; } = TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Kyiv", out var zone)
        ? zone : TimeZoneInfo.FindSystemTimeZoneById("FLE Standard Time");
}
