using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Ledger.Application.Balances;
using CoinBucket.Modules.Ledger.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Ledger.Infrastructure.Endpoints;

internal static class Tags
{
    public const string Ledger = "Ledger";

    public const string LedgerAdmin = "Ledger Admin";
}

/// <summary>
/// The user's own balances (LED-002). Amounts are informational display values; per ADR-0005 the
/// frontend treats them as exact decimals.
/// </summary>
internal sealed class GetMyBalancesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/ledger/balances",
                async (
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetBalancesQuery, IReadOnlyList<BalanceDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetBalancesQuery(user.UserId), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetMyBalances")
            .WithTags(Tags.Ledger)
            .RequireAuthorization()
            .Produces<IReadOnlyList<BalanceDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}
