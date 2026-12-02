namespace KSEMatch.Web.Pages;

public static class EventDisplay
{
    private static readonly TimeZoneInfo Kyiv = KSEMatch.Application.Models.CommunityTime.Kyiv;
    public static string When(DateTimeOffset? time) => time is { } value
        ? TimeZoneInfo.ConvertTime(value, Kyiv).ToString("ddd, d MMM yyyy 'at' HH:mm", System.Globalization.CultureInfo.GetCultureInfo("en-GB")) + " (Kyiv)"
        : "To be confirmed";
}
