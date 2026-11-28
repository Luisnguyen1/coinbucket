using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Trading.Application.Ops;
using CoinBucket.Modules.Trading.Infrastructure.Projections;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Trading.Infrastructure.Endpoints;

/// <summary>ADX-002: số liệu tổng quan vận hành sàn cho dashboard admin.</summary>
internal sealed class GetExchangeOpsOverviewEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/admin/trading/ops/overview",
                async (
                    IQueryHandler<GetExchangeOpsOverviewQuery, ExchangeOpsOverviewDto> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(new GetExchangeOpsOverviewQuery(), ct);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetTradingOpsOverview")
            .WithTags(Tags.TradingAdmin)
            .RequireAuthorization(TradingAuthorizationPolicies.Admin)
            .Produces<ExchangeOpsOverviewDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

/// <summary>ADX-002: danh sách job quyết toán, mặc định chỉ các job đang lỗi.</summary>
internal sealed class GetSettlementJobsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/admin/trading/settlements",
                async (
                    string? status,
                    int? page,
                    int? pageSize,
                    IQueryHandler<GetSettlementJobsQuery, PagedResult<SettlementJobDto>> handler,
                    CancellationToken ct
                ) =>
                {
                    var result = await handler.Handle(
                        new GetSettlementJobsQuery(status, page ?? 1, pageSize ?? 20),
                        ct
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetTradingSettlementJobs")
            .WithTags(Tags.TradingAdmin)
            .RequireAuthorization(TradingAuthorizationPolicies.Admin)
            .Produces<PagedResult<SettlementJobDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

/// <summary>ADX-002: staff thử lại một job quyết toán lỗi (idempotent, có ghi audit).</summary>
internal sealed class RetrySettlementEndpoint : IEndpoint
{
    public sealed record RetrySettlementRequest(string? Reason);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/admin/trading/settlements/{tradeId:guid}/retry",
                async (
                    Guid tradeId,
                    RetrySettlementRequest request,
                    IUserContext user,
                    HttpContext http,
                    SettlementRetryService service,
                    CancellationToken ct
                ) =>
                {
                    var result = await service.RetryAsync(
                        tradeId,
                        user.UserId,
                        request.Reason,
                        http.Connection.RemoteIpAddress?.ToString(),
                        http.Request.Headers.UserAgent.ToString(),
                        ct
                    );
                    return result.Match(Results.NoContent);
                }
            )
            .WithName("RetryTradingSettlement")
            .WithTags(Tags.TradingAdmin)
            .RequireAuthorization(TradingAuthorizationPolicies.Admin)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
}
