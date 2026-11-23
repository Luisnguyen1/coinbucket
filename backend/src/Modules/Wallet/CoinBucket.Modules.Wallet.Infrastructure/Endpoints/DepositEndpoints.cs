using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Wallet.Application;
using CoinBucket.Modules.Wallet.Application.Deposits;
using CoinBucket.Modules.Wallet.Application.Networks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;

namespace CoinBucket.Modules.Wallet.Infrastructure.Endpoints;

internal static class Tags
{
    public const string Wallet = "Wallet";

    public const string WalletAdmin = "Wallet Admin";
}

/// <summary>Public chain &amp; asset registry (CUS-002) — no authentication required.</summary>
internal sealed class GetNetworksEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/wallet/networks",
                async (
                    IQueryHandler<GetNetworksQuery, IReadOnlyList<NetworkDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetNetworksQuery(), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetWalletNetworks")
            .WithTags(Tags.Wallet)
            .Produces<IReadOnlyList<NetworkDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);
}

/// <summary>The caller's deposit address on a network, generated on first call (CUS-003).</summary>
internal sealed class GetDepositAddressEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/wallet/deposit-addresses",
                async (
                    string network,
                    IUserContext user,
                    ICommandHandler<GetOrCreateDepositAddressCommand, DepositAddressDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new GetOrCreateDepositAddressCommand(user.UserId, network),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetWalletDepositAddress")
            .WithTags(Tags.Wallet)
            .RequireAuthorization()
            .Produces<DepositAddressDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

/// <summary>The caller's deposit history with confirmation progress (CUS-004).</summary>
internal sealed class GetDepositsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/wallet/deposits",
                async (
                    string? status,
                    IUserContext user,
                    IQueryHandler<GetDepositsQuery, IReadOnlyList<DepositDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetDepositsQuery(user.UserId, status), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetWalletDeposits")
            .WithTags(Tags.Wallet)
            .RequireAuthorization()
            .Produces<IReadOnlyList<DepositDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}

/// <summary>
/// Dev/demo-only self-service deposit generator (CUS-004): the authenticated user creates a pending
/// simulated deposit the worker then confirms like any other. Only mapped in the Development
/// environment — the route does not exist elsewhere.
/// </summary>
internal sealed class SimulateDepositEndpoint(IHostEnvironment environment) : IEndpoint
{
    public sealed record SimulateDepositRequest(string Network, string AssetCode, string Amount);

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        if (!environment.IsDevelopment())
        {
            return;
        }

        app.MapPost(
                "api/wallet/deposits/simulate",
                async (
                    SimulateDepositRequest request,
                    IUserContext user,
                    ICommandHandler<SimulateDepositCommand, DepositDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new SimulateDepositCommand(user.UserId, request.Network, request.AssetCode, request.Amount),
                        cancellationToken
                    );
                    return result.Match(dto => Results.Created($"/api/wallet/deposits", dto));
                }
            )
            .WithName("SimulateWalletDeposit")
            .WithTags(Tags.Wallet)
            .RequireAuthorization()
            .Produces<DepositDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
