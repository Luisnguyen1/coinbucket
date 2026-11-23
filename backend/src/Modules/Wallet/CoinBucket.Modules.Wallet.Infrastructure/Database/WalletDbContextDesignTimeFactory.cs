using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CoinBucket.Modules.Wallet.Infrastructure.Database;

/// <summary>
/// Lets <c>dotnet ef</c> scaffold Wallet migrations without booting the API host. Only the model is
/// needed; the connection string is never used at design time.
/// </summary>
public sealed class WalletDbContextDesignTimeFactory : IDesignTimeDbContextFactory<WalletDbContext>
{
    public WalletDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<WalletDbContext>()
            .UseNpgsql("Host=localhost;Database=coinbucket;Username=coinbucket;Password=coinbucket")
            .UseSnakeCaseNamingConvention()
            .Options;
        return new WalletDbContext(options);
    }
}
