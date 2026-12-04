namespace KSEMatch.Web.Pages;

public static class EventDisplay
{
    private static readonly TimeZoneInfo Kyiv = KSEMatch.Application.Models.CommunityTime.Kyiv;
    public static string When(DateTimeOffset? time) => time is { } value
        ? TimeZoneInfo.ConvertTime(value, Kyiv).ToString("ddd, d MMM yyyy 'at' HH:mm", System.Globalization.CultureInfo.GetCultureInfo("en-GB")) + " (Kyiv)"
        : "To be confirmed";

    public static string Schedule(DateTimeOffset? start, DateTimeOffset? end, DateOnly? date = null) => (start, end) switch
    {
        (null, null) when date is { } day => FormatDay(day) + " · Time to be confirmed",
        (null, null) => "Date and time to be confirmed",
        ({ } begins, null) => When(begins) + "; end time to be confirmed",
        (null, { } ends) => "Start time to be confirmed; ends " + When(ends),
        _ => When(start) + " - " + When(end)
    };

    public static string Location(string? location) => string.IsNullOrWhiteSpace(location)
        ? "Location to be confirmed" : location;

    public static string Day(DateTimeOffset? time, DateOnly? date = null) => time is { } value
        ? FormatDay(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(value, Kyiv).DateTime))
        : date is { } day ? FormatDay(day) : "Date to be confirmed";

    private static string FormatDay(DateOnly day) =>
        day.ToString("ddd, d MMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-GB"));

    public static string Hours(DateTimeOffset? start, DateTimeOffset? end)
    {
        if (start is not { } begins) return "Time to be confirmed";
        var localStart = TimeZoneInfo.ConvertTime(begins, Kyiv);
        var label = localStart.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        if (end is { } finishes)
        {
            var localEnd = TimeZoneInfo.ConvertTime(finishes, Kyiv);
            if (localEnd.Date == localStart.Date)
                label += " - " + localEnd.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        }
        return label + " (Kyiv)";
    }
}
