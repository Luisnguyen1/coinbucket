using System.Runtime.CompilerServices;
using System.Text.Json;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Market.Application.Agent;
using CoinBucket.Modules.Market.Application.Analysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Market.Infrastructure.Endpoints;

internal sealed class GetCoinAnalysisEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/coins/{slug}/analysis",
                async (
                    string slug,
                    string? interval,
                    int? limit,
                    string? currency,
                    [FromServices] IQueryHandler<GetCoinAnalysisQuery, CoinAnalysisDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var code = currency?.Trim().ToUpperInvariant() is { Length: 3 } c ? c : "USD";
                    var result = await handler.Handle(
                        new GetCoinAnalysisQuery(slug, interval ?? "1h", limit ?? 120, code),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetCoinAnalysis")
            .WithTags(Tags.Market)
            .Produces<CoinAnalysisDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class CompareCoinsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/analysis/compare",
                async (
                    string? slugs,
                    string? interval,
                    int? limit,
                    string? currency,
                    [FromServices] IQueryHandler<CompareCoinsQuery, CoinComparisonDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var wanted = (slugs ?? string.Empty)
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Select(s => s.ToLowerInvariant())
                        .ToList();
                    var code = currency?.Trim().ToUpperInvariant() is { Length: 3 } c ? c : "USD";
                    var result = await handler.Handle(
                        new CompareCoinsQuery(wanted, interval ?? "1d", limit ?? 60, code),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("CompareCoins")
            .WithTags(Tags.Market)
            .Produces<CoinComparisonDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);
}

internal sealed class GetAiModelsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/analysis/models",
                async (
                    [FromServices] IQueryHandler<GetAiModelsQuery, IReadOnlyList<AiModelOptionDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetAiModelsQuery(), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetAiModels")
            .WithTags(Tags.Market)
            .Produces<IReadOnlyList<AiModelOptionDto>>();
}

internal sealed class AnalyzeWithAiEndpoint : IEndpoint
{
    public sealed record Request(
        IReadOnlyList<AiChatMessageDto> Messages,
        IReadOnlyList<string>? FocusSlugs = null,
        string? Methodology = null,
        string? Language = null,
        string? Interval = null,
        string? Model = null
    );

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/market/analysis/chat",
                async (
                    [FromBody] Request request,
                    [FromServices] ICommandHandler<AnalyzeWithAiCommand, AiAnalysisChatResponseDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new AnalyzeWithAiCommand(
                            request.Messages,
                            request.FocusSlugs,
                            request.Methodology ?? "comprehensive",
                            request.Language ?? "vi",
                            request.Interval ?? "1h",
                            request.Model
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("AnalyzeWithAi")
            .WithTags(Tags.Market)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Ai)
            .Produces<AiAnalysisChatResponseDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
}

internal sealed class GetMarketIntelligenceEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/intelligence",
                async (
                    string? currency,
                    [FromServices] IQueryHandler<GetMarketIntelligenceQuery, MarketIntelligenceDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var code = currency?.Trim().ToUpperInvariant() is { Length: 3 } c ? c : "USD";
                    var result = await handler.Handle(new GetMarketIntelligenceQuery(code), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetMarketIntelligence")
            .WithTags(Tags.Market)
            .Produces<MarketIntelligenceDto>()
            .ProducesValidationProblem();
}

internal sealed class ScreenCoinsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/market/screener",
                async (
                    string? rsiZone,
                    string? macdState,
                    string? trendSignal,
                    string? liquidityTier,
                    string? category,
                    int? minScore,
                    string? currency,
                    int? limit,
                    [FromServices] IQueryHandler<ScreenCoinsQuery, ScreenerResponseDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var code = string.IsNullOrWhiteSpace(currency) ? "USD" : currency.Trim().ToUpperInvariant();
                    var result = await handler.Handle(
                        new ScreenCoinsQuery(
                            NullIfEmpty(rsiZone),
                            NullIfEmpty(macdState),
                            NullIfEmpty(trendSignal),
                            NullIfEmpty(liquidityTier),
                            NullIfEmpty(category),
                            minScore,
                            code,
                            limit ?? 30
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("ScreenCoins")
            .WithTags(Tags.Market)
            .Produces<ScreenerResponseDto>()
            .ProducesValidationProblem();

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();
}

/// <summary>
/// Streams the CoinBucket AI agent (tool-calling over live market data, watchlist and alerts) as server-sent events.
/// Anonymous visitors get the research tools; signed-in users also get their watchlist and price-alert tools.
/// </summary>
internal sealed class RunMarketAgentEndpoint : IEndpoint
{
    public sealed record Request(
        IReadOnlyList<AgentChatMessage>? Messages,
        IReadOnlyList<string>? FocusSlugs = null,
        string? Language = null,
        string? Interval = null,
        string? Methodology = null,
        string? Model = null
    );

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/market/agent/chat",
                async (
                    [FromBody] Request request,
                    IUserContext user,
                    HttpContext http,
                    [FromServices] IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions> jsonOptions,
                    [FromServices] ICommandHandler<RunMarketAgentCommand, IAsyncEnumerable<AgentEvent>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var command = new RunMarketAgentCommand(
                        user.IsAuthenticated ? user.UserId : null,
                        request.Messages ?? [],
                        request.FocusSlugs?.Select(s => s?.Trim().ToLowerInvariant() ?? string.Empty).ToList(),
                        request.Language ?? "vi",
                        request.Interval ?? "1h",
                        request.Methodology ?? "comprehensive",
                        request.Model
                    );

                    var result = await handler.Handle(command, cancellationToken);
                    return result.Match(events =>
                    {
                        // Disable proxy buffering so tokens reach the browser as they are produced.
                        http.Response.Headers.CacheControl = "no-cache";
                        http.Response.Headers["X-Accel-Buffering"] = "no";
                        return TypedResults.ServerSentEvents(
                            Serialize(events, jsonOptions.Value.SerializerOptions, cancellationToken)
                        );
                    });
                }
            )
            .WithName("RunMarketAgent")
            .WithTags(Tags.Market)
            .AllowAnonymous() // research tools are public; personal tools need a signed-in user
            .RequireRateLimiting(RateLimitPolicies.Ai)
            .Produces(StatusCodes.Status200OK, contentType: "text/event-stream")
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

    // Serialize against the polymorphic base type so every event carries its "type" discriminator.
    private static async IAsyncEnumerable<string> Serialize(
        IAsyncEnumerable<AgentEvent> events,
        JsonSerializerOptions options,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        await foreach (var item in events.WithCancellation(cancellationToken))
        {
            yield return JsonSerializer.Serialize(item, options);
        }
    }
}
