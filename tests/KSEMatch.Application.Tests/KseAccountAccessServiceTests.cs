using KSEMatch.Application.Models;
using KSEMatch.Application.Services.Implementation;
using KSEMatch.Application.Settings;

namespace KSEMatch.Application.Tests;

// Business rules only: no web server, token endpoint, database, or repository mocks.
// Provider-token and claim parsing are checked separately at the web boundary.
[Trait("Category", "Business")]
public sealed class KseAccountAccessServiceTests
{
    private const string DefaultEmail = "tester@kse.org.ua";

    [Theory]
    [InlineData("tester@kse.org.ua")]
    [InlineData("teammate@kse.org.ua")]
    [InlineData("someone.new@kse.org.ua")]
    public void AnyVerifiedKseMemberIsEligible(string email)
    {
        var policy = new KseAccountAccessService(PilotSettings());

        var rejection = policy.Evaluate(GoogleIdentity(email: email));

        Assert.Equal(AccountAccessResult.Allowed, rejection);
    }

    [Fact]
    public void AccountAndDomainCaseDoNotChangeEligibility()
    {
        var settings = PilotSettings();
        settings.AllowedEmailDomain = "KSE.ORG.UA";
        settings.AllowedHostedDomains = "KSE.ORG.UA";
        var policy = new KseAccountAccessService(settings);

        var rejection = policy.Evaluate(GoogleIdentity(email: "Tester@kse.org.ua", hostedDomain: "kse.org.ua"));

        Assert.Equal(AccountAccessResult.Allowed, rejection);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public void AccountWithoutStableGoogleIdentityIsRejected(string? subject)
    {
        var policy = new KseAccountAccessService(PilotSettings());

        var rejection = policy.Evaluate(GoogleIdentity(subject: subject));

        Assert.Equal(AccountAccessResult.InvalidIdentity, rejection);
    }

    [Fact]
    public void EmailMustBeExplicitlyVerified()
    {
        var policy = new KseAccountAccessService(PilotSettings());

        var rejection = policy.Evaluate(GoogleIdentity(emailVerified: false));

        Assert.Equal(AccountAccessResult.InvalidIdentity, rejection);
    }

    [Theory]
    [InlineData("tester@gmail.com")]
    [InlineData("tester@notkse.org.ua")]
    [InlineData("tester@kse.org.ua.attacker.com")]
    [InlineData("tester@students.kse.org.ua")]
    public void EmailMustMatchTheExactPermittedDomain(string email)
    {
        var settings = PilotSettings();
        var policy = new KseAccountAccessService(settings);

        var rejection = policy.Evaluate(GoogleIdentity(email: email));

        Assert.Equal(AccountAccessResult.WrongAccount, rejection);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("tester@@kse.org.ua")]
    [InlineData(" tester@kse.org.ua")]
    [InlineData("test er@kse.org.ua")]
    public void MissingOrMalformedEmailIsRejected(string? email)
    {
        var policy = new KseAccountAccessService(PilotSettings());

        var rejection = policy.Evaluate(GoogleIdentity(email: email));

        Assert.Equal(AccountAccessResult.WrongAccount, rejection);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("attacker.com")]
    [InlineData("kse.org.ua.attacker.com")]
    public void KseEmailDoesNotReplaceConfirmedWorkspaceMembership(string? hostedDomain)
    {
        var policy = new KseAccountAccessService(PilotSettings());

        var rejection = policy.Evaluate(GoogleIdentity(hostedDomain: hostedDomain));

        Assert.Equal(AccountAccessResult.WrongAccount, rejection);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(", ;\r\n")]
    public void MissingWorkspaceConfigurationNeverGrantsAccess(string hostedDomains)
    {
        var settings = PilotSettings();
        settings.AllowedHostedDomains = hostedDomains;
        var policy = new KseAccountAccessService(settings);

        var rejection = policy.Evaluate(GoogleIdentity());

        Assert.Equal(AccountAccessResult.WrongAccount, rejection);
    }

    [Fact]
    public void MissingPermittedEmailDomainNeverGrantsAccess()
    {
        var settings = PilotSettings();
        settings.AllowedEmailDomain = "";
        var policy = new KseAccountAccessService(settings);

        var rejection = policy.Evaluate(GoogleIdentity());

        Assert.Equal(AccountAccessResult.WrongAccount, rejection);
    }

    [Fact]
    public void ConfirmedWorkspacePrimaryDomainCanDifferFromEmailDomain()
    {
        var settings = PilotSettings();
        // Illustrative primary-domain value, not a claim about KSE's actual setup.
        settings.AllowedHostedDomains = "kse.org.ua; confirmed-primary.example";
        var policy = new KseAccountAccessService(settings);

        var rejection = policy.Evaluate(GoogleIdentity(hostedDomain: "confirmed-primary.example"));

        Assert.Equal(AccountAccessResult.Allowed, rejection);
    }

    [Fact]
    public void ExtraWorkspaceDomainsDoNotWidenThePermittedEmailDomain()
    {
        var settings = PilotSettings();
        settings.AllowedHostedDomains = "kse.org.ua; confirmed-primary.example";
        var policy = new KseAccountAccessService(settings);

        var rejection = policy.Evaluate(GoogleIdentity(email: "tester@gmail.com", hostedDomain: "confirmed-primary.example"));

        Assert.Equal(AccountAccessResult.WrongAccount, rejection);
    }

    private static KseAccessSettings PilotSettings() => new()
    {
        AllowedEmailDomain = "kse.org.ua",
        AllowedHostedDomains = "kse.org.ua",
    };

    private static ExternalIdentityModel GoogleIdentity(string? email = DefaultEmail, string? hostedDomain = "kse.org.ua",
        bool emailVerified = true, string? subject = "google-subject-1")
        => new(subject, email, emailVerified, hostedDomain);
}
