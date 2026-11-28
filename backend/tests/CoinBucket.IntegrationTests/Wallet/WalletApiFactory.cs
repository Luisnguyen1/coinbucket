using CoinBucket.Modules.Wallet.Infrastructure;
using CoinBucket.Modules.Wallet.Infrastructure.Database;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace CoinBucket.IntegrationTests.Wallet;

/// <summary>
/// Boots the real API against throwaway TimescaleDB + Redis containers WITH the Wallet module
/// attached (host wiring lands with the orchestrator, so this fixture registers the module and
/// migrates the wallet schema itself — same approach as LedgerApiFactory). Workers are tuned for
/// tests: simulated deposits off (tests drive DepositProcessor directly), withdrawal processing ticks
/// every second and simulated broadcasts confirm instantly.
/// </summary>
public sealed class WalletApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("timescale/timescaledb:latest-pg17")
        .WithDatabase("coinbucket")
        .WithUsername("coinbucket")
        .WithPassword("coinbucket")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    private readonly IContainer _mailpit = new ContainerBuilder("axllent/mailpit:latest")
        .WithPortBinding(1025, true)
        .Build();

    public const string AdminRole = "wallet-admin";

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync(), _mailpit.StartAsync());

        // Force host start (runs Program's migrations), then migrate the wallet schema for this fixture.
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<WalletDbContext>().Database.MigrateAsync();
    }

    public HttpClient CreateHttpsClient() =>
        // HTTPS base address so the Secure refresh-token cookie behaves like the shared ApiFactory.
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Database", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("MarketData:Provider", "Simulated");
        builder.UseSetting("MarketData:EnableSync", "false");
        builder.UseSetting("RateLimiting:AuthPermitsPerMinute", "1000");
        builder.UseSetting("RateLimiting:AuthMailPermitsPerMinute", "1000");
        builder.UseSetting("RateLimiting:Auth:Login:PermitLimit", "1000");
        builder.UseSetting("RateLimiting:Auth:Register:PermitLimit", "1000");
        builder.UseSetting("RateLimiting:Auth:Reset:PermitLimit", "1000");
        builder.UseSetting("Email:Smtp:Host", _mailpit.Hostname);
        builder.UseSetting("Email:Smtp:Port", _mailpit.GetMappedPublicPort(1025).ToString());
        builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", "");
        builder
            .ConfigureServices((context, services) => services.AddWalletModule(context.Configuration))
            .UseSetting("Wallet:DepositSimulation:Enabled", "false")
            .UseSetting("Wallet:WithdrawalProcessing:IntervalSeconds", "1")
            .UseSetting("Wallet:CustodySimulator:ConfirmationSeconds", "0")
            .UseSetting("Wallet:Reconciliation:IntervalSeconds", "0");
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
        await _mailpit.DisposeAsync();
    }

    /// <summary>Grants the "wallet-admin" role straight into Identity's tables (roles are enriched per request).</summary>
    public async Task GrantAdminRoleAsync(Guid userId)
    {
        var connectionString = Services.GetRequiredService<IConfiguration>().GetConnectionString("Database");
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        await using var role = connection.CreateCommand();
        role.CommandText = """
            INSERT INTO identity.roles (id, name, normalized_name, concurrency_stamp)
            VALUES (@id, @name, @upper, @stamp)
            ON CONFLICT (normalized_name) DO NOTHING
            """;
        role.Parameters.AddWithValue("id", Guid.NewGuid());
        role.Parameters.AddWithValue("name", AdminRole);
        role.Parameters.AddWithValue("upper", AdminRole.ToUpperInvariant());
        role.Parameters.AddWithValue("stamp", Guid.NewGuid().ToString("N"));
        await role.ExecuteNonQueryAsync();

        await using var grant = connection.CreateCommand();
        grant.CommandText = """
            INSERT INTO identity.user_roles (user_id, role_id)
            SELECT @userId, id FROM identity.roles WHERE normalized_name = @upper
            ON CONFLICT DO NOTHING
            """;
        grant.Parameters.AddWithValue("userId", userId);
        grant.Parameters.AddWithValue("upper", AdminRole.ToUpperInvariant());
        await grant.ExecuteNonQueryAsync();

        // RolesClaimsTransformation caches role lists for 60s; drop the entry so the grant applies now.
        await Services.GetRequiredService<HybridCache>().RemoveAsync($"identity:roles:{userId}");
    }

    /// <summary>
    /// Marks a user as KYC Tier1 Approved (Tier0 has a zero withdraw cap, so withdrawal tests need it).
    /// </summary>
    public async Task ApproveKycTier1Async(Guid userId)
    {
        var connectionString = Services.GetRequiredService<IConfiguration>().GetConnectionString("Database");
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        await using var profile = connection.CreateCommand();
        profile.CommandText = """
            INSERT INTO kyc.kyc_profiles
                (id, user_id, tier, status, provider_reference, submitted_at, decided_at, decided_by,
                 rejection_reason, recheck_due_at, created_at, updated_at)
            VALUES (@id, @userId, 'Tier1', 'Approved', @reference, now(), now(), NULL, NULL, NULL, now(), now())
            ON CONFLICT DO NOTHING
            """;
        profile.Parameters.AddWithValue("id", Guid.NewGuid());
        profile.Parameters.AddWithValue("userId", userId);
        profile.Parameters.AddWithValue("reference", $"sim-{userId:N}");
        await profile.ExecuteNonQueryAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class WalletCollection : ICollectionFixture<WalletApiFactory>
{
    public const string Name = "wallet-api";
}
