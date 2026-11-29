using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Trading.Application.Convert;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Trading.Infrastructure.Endpoints;

/// <summary>
/// Convert / instant swap (PRD-001, PINNED FE CONTRACT).
/// POST /api/trading/convert/quote {fromAsset, toAsset, fromAmount} →
/// { quoteId, fromAsset, toAsset, fromAmount, toAmount, price, expiresAt, route } (amounts as strings);
/// valid for a short window (default 15s). POST /api/trading/convert/execute {quoteId} (auth,
/// Idempotency-Key supported) → { quoteId, fromAsset, toAsset, fromAmount, toAmount, avgPrice } or
/// Trading.ConvertSlippageExceeded / Trading.ConvertQuoteExpired when the window lapsed.
/// </summary>
internal sealed class CreateConvertQuoteEndpoint : IEndpoint
{
    public sealed record CreateConvertQuoteRequest(string FromAsset, string ToAsset, string FromAmount);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/trading/convert/quote",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] CreateConvertQuoteRequest request,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<CreateConvertQuoteCommand, ConvertQuoteDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new CreateConvertQuoteCommand(
                            user.UserId,
                            request.FromAsset,
                            request.ToAsset,
                            request.FromAmount
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("CreateConvertQuote")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .Produces<ConvertQuoteDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class ExecuteConvertEndpoint : IEndpoint
{
    public sealed record ExecuteConvertRequest(Guid QuoteId);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/trading/convert/execute",
                async (
                    [Microsoft.AspNetCore.Mvc.FromBody] ExecuteConvertRequest request,
                    IUserContext user,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<ExecuteConvertCommand, ConvertResultDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new ExecuteConvertCommand(user.UserId, request.QuoteId),
                        cancellationToken
                    );
                    return result.IsSuccess ? Results.Ok(result.Value) : TradingProblem.ToProblem(result.Error);
                }
            )
            .WithName("ExecuteConvert")
            .WithTags(Tags.Trading)
            .RequireAuthorization()
            .AddEndpointFilter<IdempotencyKeyFilter>()
            .Produces<ConvertResultDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}
