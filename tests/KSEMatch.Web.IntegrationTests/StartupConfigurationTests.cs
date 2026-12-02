namespace KSEMatch.Web.IntegrationTests;

public sealed class StartupConfigurationTests
{
    [Theory]
    [InlineData("Site:PublicOrigin", "http://localhost:7147", "public HTTPS origin")]
    [InlineData("Site:PublicOrigin", "https://localhost:7147/other-path", "public HTTPS origin")]
    [InlineData("Site:ContactEmail", "", "project support address")]
    [InlineData("Authentication:Google:AllowedHostedDomains", "", "AllowedHostedDomains")]
    public void InvalidDeploymentSettingsAreRejectedBeforeServingRequests(string key, string value, string explanation)
    {
        using var factory = new LoginWebFactory();
        factory.ConfigurationOverrides[key] = value;

        var failure = Assert.ThrowsAny<Exception>(() => factory.Browser());

        Assert.Contains(explanation, failure.ToString());
    }
}
