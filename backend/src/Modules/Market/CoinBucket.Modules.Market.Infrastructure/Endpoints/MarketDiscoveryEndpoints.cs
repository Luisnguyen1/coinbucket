using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Application.Categories;
using CoinBucket.Modules.Market.Application.Coins;
using CoinBucket.Modules.Market.Application.Fx;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Market.Infrastructure.Endpoints;

internal sealed class GetHighlightsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/highlights",
                async (
                    string? currency,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetHighlightsQuery, HighlightsDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var code = currency?.Trim().ToUpperInvariant() is { Length: 3 } c ? c : "USD";
                    var result = await handler.Handle(new GetHighlightsQuery(code), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetHighlights")
            .WithTags(Tags.Market)
            .Produces<HighlightsDto>()
            .ProducesValidationProblem();
}

internal sealed class GetSparklinesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/sparklines",
                async (
                    string slugs,
                    int? days,
                    string? currency,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetSparklinesQuery, SparklinesDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var wanted = slugs
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .ToList();
                    var code = currency?.Trim().ToUpperInvariant() is { Length: 3 } c ? c : "USD";
                    var result = await handler.Handle(
                        new GetSparklinesQuery(wanted, days ?? 7, code),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetSparklines")
            .WithTags(Tags.Market)
            .Produces<SparklinesDto>()
            .ProducesValidationProblem();
}

internal sealed class GetFxRatesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/fx",
                async (IQueryHandler<GetFxRatesQuery, FxSnapshot> handler, CancellationToken cancellationToken) =>
                {
                    var result = await handler.Handle(new GetFxRatesQuery(), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetFxRates")
            .WithTags(Tags.Market)
            .Produces<FxSnapshot>();
}

internal sealed class GetCategoriesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/categories",
                async (
                    string? currency,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetCategoriesQuery, IReadOnlyList<CategorySummaryDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var code = currency?.Trim().ToUpperInvariant() is { Length: 3 } c ? c : "USD";
                    var result = await handler.Handle(new GetCategoriesQuery(code), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetCategories")
            .WithTags(Tags.Market)
            .Produces<IReadOnlyList<CategorySummaryDto>>()
            .ProducesValidationProblem();
}

internal sealed class GetCategoryEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/categories/{id}",
                async (
                    string id,
                    string? currency,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetCategoryQuery, CategoryDetailDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var code = currency?.Trim().ToUpperInvariant() is { Length: 3 } c ? c : "USD";
                    var result = await handler.Handle(new GetCategoryQuery(id, code), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetCategory")
            .WithTags(Tags.Market)
            .Produces<CategoryDetailDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);
}
