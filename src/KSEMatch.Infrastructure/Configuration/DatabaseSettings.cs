namespace KSEMatch.Infrastructure.Configuration;

public sealed class DatabaseSettings
{
    public string ConnectionString { get; set; } = "";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ConnectionString);
}
