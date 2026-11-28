using CoinBucket.Modules.Ledger.Infrastructure;
using CoinBucket.Modules.Ledger.Infrastructure.Database;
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

namespace CoinBucket.IntegrationTests.Ledger;

/// <summary>
/// Boots the real API against throwaway TimescaleDB + Redis containers WITH the Ledger module
/// attached (ApiFactory is sealed and does not register Ledger yet — the host wiring lands with the
/// orchestrator, so this fixture registers the module and migrates the ledger schema itself).
/// Mirrors ApiFactory's setup; market seeding is skipped (ledger tests do not need it).
/// </summary>
public sealed class LedgerApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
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

    public const string AdminRole = "ledger-admin";

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync(), _mailpit.StartAsync());

        // Force host start (runs Program's migrations), then migrate the ledger schema for this fixture.
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LedgerDbContext>().Database.MigrateAsync();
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
        builder.ConfigureServices((context, services) => services.AddLedgerModule(context.Configuration));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
        await _mailpit.DisposeAsync();
    }

    /// <summary>Grants the "ledger-admin" role straight into Identity's tables (roles are enriched per request).</summary>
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
}

[CollectionDefinition(Name)]
public sealed class LedgerCollection : ICollectionFixture<LedgerApiFactory>
{
    public const string Name = "ledger-api";
}
