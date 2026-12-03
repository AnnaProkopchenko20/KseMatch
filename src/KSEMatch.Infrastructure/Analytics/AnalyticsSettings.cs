namespace KSEMatch.Infrastructure.Analytics;

public sealed class AnalyticsSettings
{
    public bool Enabled { get; set; }
    public Guid[] TestUserIds { get; set; } = [];
}
