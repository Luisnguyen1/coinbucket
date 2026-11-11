using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CoinBucket.Modules.Identity.Infrastructure.Database;

/// <summary>
/// Lets `dotnet ef` design-time commands run against this project alone, without a runnable host.
/// Matches the runtime configuration in <c>AddModuleDbContext</c> (schema-owned history table,
/// snake_case naming). The connection string is never opened by `migrations add`.
/// </summary>
internal sealed class IdentityModuleDbContextFactory : IDesignTimeDbContextFactory<IdentityModuleDbContext>
{
    public IdentityModuleDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<IdentityModuleDbContext>()
            .UseNpgsql(
                "Host=localhost;Database=coinbucket;Username=coinbucket;Password=coinbucket",
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", IdentityModuleDbContext.Schema)
            )
            .UseSnakeCaseNamingConvention()
            .Options;

        return new IdentityModuleDbContext(options);
    }
}
