using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Market.Application.Sync;
using CoinBucket.Modules.Market.Infrastructure.Ai;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace CoinBucket.IntegrationTests.Infrastructure;

/// <summary>
/// Boots the real API against throwaway TimescaleDB + Redis containers (requires Docker).
/// Uses the simulated market data provider with the background worker disabled; tests trigger syncs explicitly.
/// Mailpit gives the SMTP-sending paths (verification, reset) a real listener (UI at its mapped 8025 port).
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("timescale/timescaledb:latest-pg17")
        .WithDatabase("coinbucket")
        .WithUsername("coinbucket")
        .WithPassword("coinbucket")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    // No explicit wait strategy: email sending is best-effort by design, and Mailpit's SMTP listener is up
    // within the container-start window the first test needs it.
    private readonly IContainer _mailpit = new ContainerBuilder("axllent/mailpit:latest")
        .WithPortBinding(1025, true)
        .Build();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync(), _mailpit.StartAsync());

        // Force host start (runs migrations) and seed market data once for all tests.
        await using var scope = Services.CreateAsyncScope();
        var sync = scope.ServiceProvider.GetRequiredService<MarketDataSyncService>();
        await sync.SyncAsync(topCoins: 20, TestContext.Current.CancellationToken);
        await sync.BackfillHistoryAsync(maxCoins: 3, days: 2, TestContext.Current.CancellationToken);
    }

    public HttpClient CreateHttpsClient() =>
        // HTTPS base address so the Secure refresh-token cookie is stored and sent back.
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Database", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("MarketData:Provider", "Simulated");
        builder.UseSetting("MarketData:EnableSync", "false");
        builder.UseSetting("Email:Provider", "InMemory");
        builder.UseSetting("Email:Smtp:Host", _mailpit.Hostname);
        builder.UseSetting("Email:Smtp:Port", _mailpit.GetMappedPublicPort(1025).ToString());
        builder.UseSetting("RateLimiting:AuthPermitsPerMinute", "1000");
        builder.UseSetting("RateLimiting:AuthMailPermitsPerMinute", "1000");
        builder.UseSetting("RateLimiting:Auth:Login:PermitLimit", "1000");
        builder.UseSetting("RateLimiting:Auth:Register:PermitLimit", "1000");
        builder.UseSetting("RateLimiting:Auth:Reset:PermitLimit", "1000");
        builder.UseSetting("RateLimiting:Ai:PermitLimit", "1000");
        builder.UseSetting("OTEL_EXPORTER_OTLP_ENDPOINT", "");
        builder.UseSetting("Kyc:Sumsub:WebhookSecretKey", "test-sumsub-webhook-secret");
        builder.UseSetting("Kyc:WebhookSecret", "test-webhook-secret");
        // Pin the provider so local user-secrets cannot switch the test host to a real provider.
        builder.UseSetting("Kyc:Provider", "Fake");
        // Google stays disabled in configuration; the test host registers the same scheme names with
        // a deterministic fake handler, so the OAuth round trip never leaves the test server.
        builder.ConfigureTestServices(services =>
        {
            // Never call the real LLM from tests (a developer's .env key would otherwise be picked up):
            // with no key the AI agent deterministically uses its quantitative fallback.
            services.AddSingleton<IOptions<OpenRouterOptions>>(Options.Create(new OpenRouterOptions { ApiKey = "" }));
            services.AddSingleton<KycEventRecorder>();
            services.AddSingleton<IIntegrationEventHandler<KycVerificationStatusChangedIntegrationEvent>>(sp =>
                sp.GetRequiredService<KycEventRecorder>()
            );
            services
                .AddAuthentication()
                .AddCookie(
                    FakeGoogleHandler.ExternalCookieScheme,
                    cookie =>
                    {
                        cookie.Cookie.Name = "cb_ext";
                        cookie.Cookie.HttpOnly = true;
                        cookie.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                        cookie.Cookie.SameSite = SameSiteMode.Lax;
                        cookie.Cookie.Path = "/api/auth/external";
                        cookie.Cookie.IsEssential = true;
                        cookie.ExpireTimeSpan = TimeSpan.FromMinutes(5);
                    }
                )
                .AddScheme<AuthenticationSchemeOptions, FakeGoogleHandler>("Google", "Fake Google", _ => { });
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
        await _mailpit.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
