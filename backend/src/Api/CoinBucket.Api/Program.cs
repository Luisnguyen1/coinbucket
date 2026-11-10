using CoinBucket.Api.Extensions;
using CoinBucket.BuildingBlocks.Application;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Database;
using CoinBucket.BuildingBlocks.Infrastructure.Email;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.Modules.Identity.Infrastructure;
using CoinBucket.Modules.Identity.Infrastructure.Database;
using CoinBucket.Modules.Market.Infrastructure;
using CoinBucket.Modules.Market.Infrastructure.Database;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.AddObservability();
builder.Services.AddApiDefaults(builder.Configuration);
builder.Services.AddBuildingBlocks();
builder.Services.AddEmailing(builder.Configuration);

// Modules: register each module here. Order does not matter; modules never call each other's internals.
builder.Services.AddIdentityModule(builder.Configuration);
builder.Services.AddMarketModule(builder.Configuration);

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
}

await app.RunAsync();

// Exposed for WebApplicationFactory in integration tests.
public partial class Program;
