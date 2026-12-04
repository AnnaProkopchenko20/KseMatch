namespace KSEMatch.Application.Models;

public static class CommunityTime
{
    public static TimeZoneInfo Kyiv { get; } = TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Kyiv", out var zone)
        ? zone : TimeZoneInfo.FindSystemTimeZoneById("FLE Standard Time");

    public static DateTimeOffset StartOfDayUtc(DateTimeOffset instant)
    {
        var localMidnight = DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(instant, Kyiv).Date, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(localMidnight, Kyiv));
    }
}
