using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Wallet.Application;
using CoinBucket.Modules.Wallet.Application.Reconciliation;
using CoinBucket.Modules.Wallet.Application.Withdrawals;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Wallet.Infrastructure.Endpoints;

/// <summary>Withdrawal review queue + decisions (CUS-006) and reconciliation results (RCN-001).</summary>
internal sealed class GetWithdrawalQueueEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/wallet/admin/withdrawals",
                async (
                    string? status,
                    int? page,
                    int? pageSize,
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetWithdrawalQueueQuery, PagedResult<WithdrawalDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new GetWithdrawalQueueQuery(status, page ?? 1, pageSize ?? 20),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetWalletWithdrawalQueue")
            .WithTags(Tags.WalletAdmin)
            .RequireAuthorization(WalletAuthorizationPolicies.Admin)
            .Produces<PagedResult<WithdrawalDto>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}

internal sealed class ApproveWithdrawalEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/wallet/admin/withdrawals/{withdrawalId:guid}/approve",
                async (
                    Guid withdrawalId,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<ApproveWithdrawalCommand, WithdrawalDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new ApproveWithdrawalCommand(
                            withdrawalId,
                            user.UserId,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("ApproveWalletWithdrawal")
            .WithTags(Tags.WalletAdmin)
            .RequireAuthorization(WalletAuthorizationPolicies.Admin)
            .Produces<WithdrawalDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

internal sealed class RejectWithdrawalEndpoint : IEndpoint
{
    public sealed record RejectWithdrawalRequest(string Reason);

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/wallet/admin/withdrawals/{withdrawalId:guid}/reject",
                async (
                    Guid withdrawalId,
                    [Microsoft.AspNetCore.Mvc.FromBody] RejectWithdrawalRequest request,
                    IUserContext user,
                    HttpContext http,
                    [Microsoft.AspNetCore.Mvc.FromServices] ICommandHandler<RejectWithdrawalCommand, WithdrawalDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new RejectWithdrawalCommand(
                            withdrawalId,
                            user.UserId,
                            request.Reason,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(Results.Ok);
                }
            )
            .WithName("RejectWalletWithdrawal")
            .WithTags(Tags.WalletAdmin)
            .RequireAuthorization(WalletAuthorizationPolicies.Admin)
            .Produces<WithdrawalDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

/// <summary>Latest on-chain vs ledger reconciliation run (RCN-001).</summary>
internal sealed class GetReconciliationEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/wallet/admin/reconciliation",
                async (
                    [Microsoft.AspNetCore.Mvc.FromServices] IQueryHandler<GetReconciliationQuery, ReconciliationReportDto?> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetReconciliationQuery(), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetWalletReconciliation")
            .WithTags(Tags.WalletAdmin)
            .RequireAuthorization(WalletAuthorizationPolicies.Admin)
            .Produces<ReconciliationReportDto?>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
}
