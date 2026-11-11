using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CoinBucket.Modules.Kyc.Infrastructure.Database;

/// <summary>
/// Lets <c>dotnet ef</c> scaffold Kyc migrations without booting the API host. Only the model is
/// needed; the connection string is never used at design time.
/// </summary>
public sealed class KycDbContextDesignTimeFactory : IDesignTimeDbContextFactory<KycDbContext>
{
    public KycDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<KycDbContext>()
            .UseNpgsql("Host=localhost;Database=coinbucket;Username=coinbucket;Password=coinbucket")
            .UseSnakeCaseNamingConvention()
            .Options;
        return new KycDbContext(options);
    }
}
