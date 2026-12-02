namespace KSEMatch.Infrastructure.Configuration;

public sealed class GoogleLoginOptions
{
    public const string SectionName = "Authentication:Google";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret);
}
