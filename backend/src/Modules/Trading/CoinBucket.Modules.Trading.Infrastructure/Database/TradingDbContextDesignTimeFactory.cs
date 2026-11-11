using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CoinBucket.Modules.Trading.Infrastructure.Database;

/// <summary>
/// Lets <c>dotnet ef</c> scaffold Trading migrations without booting the API host (which does not
/// necessarily reference this module yet). Only the model matters at design time.
/// </summary>
public sealed class TradingDbContextDesignTimeFactory : IDesignTimeDbContextFactory<TradingDbContext>
{
    public TradingDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<TradingDbContext>()
            .UseNpgsql("Host=localhost;Database=coinbucket;Username=coinbucket;Password=coinbucket")
            .UseSnakeCaseNamingConvention()
            .Options;
        return new TradingDbContext(options);
    }
}
