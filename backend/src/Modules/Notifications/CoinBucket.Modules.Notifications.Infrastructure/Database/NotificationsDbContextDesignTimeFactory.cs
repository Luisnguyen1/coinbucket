using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CoinBucket.Modules.Notifications.Infrastructure.Database;

/// <summary>
/// Lets <c>dotnet ef</c> generate migrations for the Notifications module without booting the API host.
/// Only the model is needed to scaffold a migration; the connection string is never used at design time.
/// </summary>
public sealed class NotificationsDbContextDesignTimeFactory : IDesignTimeDbContextFactory<NotificationsDbContext>
{
    public NotificationsDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<NotificationsDbContext>()
            .UseNpgsql("Host=localhost;Database=coinbucket;Username=coinbucket;Password=coinbucket")
            .UseSnakeCaseNamingConvention()
            .Options;
        return new NotificationsDbContext(options);
    }
}
