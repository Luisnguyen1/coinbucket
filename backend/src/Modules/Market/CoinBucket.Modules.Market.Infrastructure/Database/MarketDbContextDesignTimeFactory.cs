using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CoinBucket.Modules.Market.Infrastructure.Database;

/// <summary>
/// Lets <c>dotnet ef</c> generate migrations for the Market module without booting the API host
/// (the host project is not always buildable in parallel-workload situations). Only the model is needed
/// to scaffold a migration; the connection string is never used at design time.
/// </summary>
public sealed class MarketDbContextDesignTimeFactory : IDesignTimeDbContextFactory<MarketDbContext>
{
    public MarketDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MarketDbContext>()
            .UseNpgsql("Host=localhost;Database=coinbucket;Username=coinbucket;Password=coinbucket")
            .UseSnakeCaseNamingConvention()
            .Options;
        return new MarketDbContext(options);
    }
}
