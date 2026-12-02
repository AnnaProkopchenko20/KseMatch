using KSEMatch.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace KSEMatch.Web.Configuration;

// Tooling creates the schema without starting the web app or loading its OAuth/certificate secrets.
public sealed class MigrationDbContextFactory : IDesignTimeDbContextFactory<KseMatchDbContext>
{
    public KseMatchDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<KseMatchDbContext>()
        .UseNpgsql(Environment.GetEnvironmentVariable("KSEMATCH_MIGRATION_CONNECTION") ??
            "Host=localhost;Database=ksematch_design;Username=design_only;SSL Mode=VerifyFull")
        .Options);
}
