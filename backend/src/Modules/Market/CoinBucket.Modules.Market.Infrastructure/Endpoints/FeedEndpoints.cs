using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Market.Application.Global;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Market.Infrastructure.Endpoints;

internal sealed class GetMarketFeedStatusEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/feed-status",
                async (
                    [Microsoft.AspNetCore.Mvc.FromServices]
                        IQueryHandler<GetMarketFeedStatusQuery, MarketFeedStatusDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetMarketFeedStatusQuery(), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .AllowAnonymous()
            .WithName("GetMarketFeedStatus")
            .WithTags(Tags.Market)
            .Produces<MarketFeedStatusDto>();
}