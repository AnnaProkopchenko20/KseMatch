using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using KSEMatch.Infrastructure;
using KSEMatch.Infrastructure.Persistence;
using KSEMatch.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace KSEMatch.Web.IntegrationTests;

public sealed class KeyRingSafetyTests
{
    private static X509Certificate2 Certificate()
    {
        using var rsa = RSA.Create(2048);
        return new CertificateRequest("CN=Test only", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
    }

    [Fact]
    public void SetupCertificateCanRoundTripThroughEncryptedPem()
    {
        using var certificate = Certificate();
        using var rsa = certificate.GetRSAPrivateKey()!;
        var keyPem = rsa.ExportEncryptedPkcs8PrivateKeyPem("Test-only-password-123",
            new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 200_000));
        using var imported = X509Certificate2.CreateFromEncryptedPem(certificate.ExportCertificatePem(), keyPem, "Test-only-password-123");
        Assert.True(imported.HasPrivateKey);
        Assert.NotNull(imported.GetRSAPrivateKey());
    }

    [Fact]
    public void InfrastructureLoadsTheSameCertificateFormatAsTheSetupHelper()
    {
        using var certificate = Certificate(); using var rsa = certificate.GetRSAPrivateKey()!;
        var key = rsa.ExportEncryptedPkcs8PrivateKeyPem("Configuration-test-password-123",
            new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 200_000));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:KSEMatch"] = "Host=localhost;Database=test;Username=test;SSL Mode=VerifyFull",
            ["DataProtection:CertificatePemBase64"] = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(certificate.ExportCertificatePem())),
            ["DataProtection:PrivateKeyPemBase64"] = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(key)),
            ["DataProtection:CertificatePassword"] = "Configuration-test-password-123"
        }).Build();
        var services = new ServiceCollection(); services.AddLogging(); services.AddSingleton<IConfiguration>(config);
        services.AddInfrastructure(config, new TestEnvironment());
        using var provider = services.BuildServiceProvider();
        var loaded = provider.GetRequiredService<X509Certificate2>();
        Assert.True(loaded.HasPrivateKey); Assert.Equal(certificate.Thumbprint, loaded.Thumbprint);
        using var db = provider.GetRequiredService<IDbContextFactory<KseMatchDbContext>>().CreateDbContext();
        var databaseConnection = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
        Assert.Equal(SslMode.VerifyFull, databaseConnection.SslMode);
        Assert.Equal(GssEncryptionMode.Disable, databaseConnection.GssEncryptionMode);
    }

    [Fact]
    public async Task WrongCertificateFailsValidationWithoutAddingReplacementKeys()
    {
        using var correct = Certificate(); using var wrong = Certificate();
        var factory = new PooledDbContextFactory<KseMatchDbContext>(new DbContextOptionsBuilder<KseMatchDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString(), new InMemoryDatabaseRoot()).Options);
        var repository = new DatabaseKeyRepository(factory);
        ServiceProvider Provider(X509Certificate2 certificate)
        {
            var services = new ServiceCollection(); services.AddLogging();
            services.AddDataProtection().SetApplicationName("KeySafety").ProtectKeysWithCertificate(certificate)
                .AddKeyManagementOptions(o => o.XmlRepository = repository);
            return services.BuildServiceProvider();
        }
        using (var original = Provider(correct)) original.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Protect("private");
        var before = repository.GetAllElements().Count;
        using var bad = Provider(wrong);
        var validation = new KeyRingValidationService(bad.GetRequiredService<IKeyManager>(), bad.GetRequiredService<IDataProtectionProvider>());
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => validation.StartAsync(CancellationToken.None));
        Assert.Contains("correct protecting certificate", exception.Message);
        Assert.Equal(before, repository.GetAllElements().Count);
    }

    [Fact]
    public void PlaintextPersistedKeyIsRejected()
    {
        var factory = new PooledDbContextFactory<KseMatchDbContext>(new DbContextOptionsBuilder<KseMatchDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString(), new InMemoryDatabaseRoot()).Options);
        using var db = factory.CreateDbContext();
        db.ProtectionKeys.Add(new() { Xml = "<key><descriptor><secret>unprotected</secret></descriptor></key>" }); db.SaveChanges();
        Assert.Throws<InvalidOperationException>(() => new DatabaseKeyRepository(factory).GetAllElements());
    }

    [Theory]
    [InlineData("Host=localhost;Database=test;Username=test;SSL Mode=Require", null, "SSL Mode=VerifyFull")]
    [InlineData("Host=localhost;Database=test;Username=test;SSL Mode=VerifyFull", null, "CertificatePemBase64")]
    [InlineData("Host=localhost;Database=test;Username=test;SSL Mode=VerifyFull", "invalid", "certificate is invalid")]
    public void DatabaseConfigurationCannotSilentlyDowngradeProtection(string connection, string? certificate, string expected)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["ConnectionStrings:KSEMatch"] = connection, ["DataProtection:CertificatePemBase64"] = certificate,
            ["DataProtection:PrivateKeyPemBase64"] = certificate }).Build();
        var error = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(config, new TestEnvironment()));
        Assert.Contains(expected, error.Message);
    }

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "KSEMatchTests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
