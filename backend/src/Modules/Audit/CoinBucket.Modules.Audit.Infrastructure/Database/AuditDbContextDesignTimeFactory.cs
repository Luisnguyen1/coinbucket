using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CoinBucket.Modules.Audit.Infrastructure.Database;

/// <summary>
/// Lets <c>dotnet ef</c> scaffold Audit migrations without booting the API host. Only the model is
/// needed; the connection string is never used at design time.
/// </summary>
public sealed class AuditDbContextDesignTimeFactory : IDesignTimeDbContextFactory<AuditDbContext>
{
    public AuditDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AuditDbContext>()
            .UseNpgsql("Host=localhost;Database=coinbucket;Username=coinbucket;Password=coinbucket")
            .UseSnakeCaseNamingConvention()
            .Options;
        return new AuditDbContext(options);
    }
}
