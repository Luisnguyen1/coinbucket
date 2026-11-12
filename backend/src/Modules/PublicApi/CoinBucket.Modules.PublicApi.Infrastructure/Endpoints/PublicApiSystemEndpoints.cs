using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.PublicApi.Infrastructure.Endpoints;

internal static class Tags
{
    public const string System = "Public API — System";

    public const string MarketData = "Public API — Market Data";

    public const string Account = "Public API — Account";

    public const string Trading = "Public API — Trading";

    public const string UserDataStream = "Public API — User Data Stream";
}

/// <summary>GET /api/v1/ping → {} — liveness probe, weight 1 (API-001).</summary>
internal sealed class V1PingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet("api/v1/ping", () => Results.Ok(new { }))
            .WithName("V1Ping")
            .WithTags(Tags.System)
            .Produces<object>();
}

/// <summary>GET /api/v1/time → {serverTime} in milliseconds — clock sync for request signing, weight 1.</summary>
internal sealed class V1TimeEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/v1/time",
                (TimeProvider time) => Results.Ok(new ServerTimeDto(time.GetUtcNow().ToUnixTimeMilliseconds()))
            )
            .WithName("V1Time")
            .WithTags(Tags.System)
            .Produces<ServerTimeDto>();
}
