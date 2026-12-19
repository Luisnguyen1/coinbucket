using CoinBucket.Api.Extensions;
using CoinBucket.BuildingBlocks.Application;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Email;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Audit.Infrastructure;
using CoinBucket.Modules.Audit.Infrastructure.Database;
using CoinBucket.Modules.Identity.Infrastructure;
using CoinBucket.Modules.Identity.Infrastructure.Database;
using CoinBucket.Modules.Kyc.Infrastructure;
using CoinBucket.Modules.Kyc.Infrastructure.Database;
using CoinBucket.Modules.Ledger.Infrastructure;
using CoinBucket.Modules.Ledger.Infrastructure.Database;
using CoinBucket.Modules.Market.Infrastructure;
using CoinBucket.Modules.Market.Infrastructure.Database;
using CoinBucket.Modules.Notifications.Infrastructure;
using CoinBucket.Modules.Notifications.Infrastructure.Database;
using CoinBucket.Modules.PublicApi.Infrastructure;
using CoinBucket.Modules.Trading.Infrastructure;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using CoinBucket.Modules.Wallet.Infrastructure;
using CoinBucket.Modules.Wallet.Infrastructure.Database;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
{
    // Local convenience only: deployed environments use env vars or a vault.
    builder.Configuration.AddDotEnvOpenRouterFallback();
}

// Email links, Google sign-in redirects and passkeys all derive from App:FrontendBaseUrl.
builder.AddPublicUrlDefaults();

builder.AddObservability();
builder.Services.AddApiDefaults(builder.Configuration);
builder.Services.AddBuildingBlocks();
builder.Services.AddEmailing(builder.Configuration);

// Modules: register each module here. Order does not matter; modules never call each other's internals.
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddMarketModule(builder.Configuration);
builder.Services.AddKycModule(builder.Configuration);
builder.Services.AddAuditModule(builder.Configuration);
builder.Services.AddNotificationsModule(builder.Configuration);
builder.Services.AddTradingModule(builder.Configuration);
builder.Services.AddLedgerModule(builder.Configuration);
builder.Services.AddPublicApiModule(builder.Configuration);
builder.Services.AddWalletModule(builder.Configuration);

builder.Services.AddHandlerDecorators();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
else
{
    app.UseHsts();
}

app.UseCors(ApiDefaults.CorsPolicy);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapEndpoints();
app.MapHealthEndpoints();

if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    await app.MigrateDatabaseAsync<IdentityModuleDbContext>();
    await app.MigrateDatabaseAsync<MarketDbContext>();
    await app.MigrateDatabaseAsync<KycDbContext>();
    await app.MigrateDatabaseAsync<AuditDbContext>();
    await app.MigrateDatabaseAsync<NotificationsDbContext>();
    await app.MigrateDatabaseAsync<TradingDbContext>();
    await app.MigrateDatabaseAsync<LedgerDbContext>();
    await app.MigrateDatabaseAsync<WalletDbContext>();
}

await app.RunAsync();

// Exposed for WebApplicationFactory in integration tests.
public partial class Program;
