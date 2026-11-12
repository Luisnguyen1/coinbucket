using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Infrastructure.Endpoints;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.Modules.Wallet.Application;
using CoinBucket.Modules.Wallet.Application.Withdrawals;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace CoinBucket.Modules.Wallet.Infrastructure.Endpoints;

/// <summary>Withdrawal request flow (CUS-005). Amount is a string per ADR-0005.</summary>
internal sealed class CreateWithdrawalEndpoint : IEndpoint
{
    public sealed record CreateWithdrawalRequest(
        string Network,
        string AssetCode,
        string Amount,
        string Address,
        string? Memo = null
    );

    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapPost(
                "api/wallet/withdrawals",
                async (
                    CreateWithdrawalRequest request,
                    IUserContext user,
                    HttpContext http,
                    ICommandHandler<CreateWithdrawalCommand, WithdrawalDto> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(
                        new CreateWithdrawalCommand(
                            user.UserId,
                            request.Network,
                            request.AssetCode,
                            request.Amount,
                            request.Address,
                            request.Memo,
                            http.Connection.RemoteIpAddress?.ToString(),
                            http.Request.Headers.UserAgent.ToString()
                        ),
                        cancellationToken
                    );
                    return result.Match(dto => Results.Created($"/api/wallet/withdrawals/{dto.Id}", dto));
                }
            )
            .WithName("CreateWalletWithdrawal")
            .WithTags(Tags.Wallet)
            .RequireAuthorization()
            .Produces<WithdrawalDto>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

/// <summary>The caller's own withdrawals (CUS-005).</summary>
internal sealed class GetMyWithdrawalsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app) =>
        app.MapGet(
                "api/wallet/withdrawals",
                async (
                    string? status,
                    IUserContext user,
                    IQueryHandler<GetWithdrawalsQuery, IReadOnlyList<WithdrawalDto>> handler,
                    CancellationToken cancellationToken
                ) =>
                {
                    var result = await handler.Handle(new GetWithdrawalsQuery(user.UserId, status), cancellationToken);
                    return result.Match(Results.Ok);
                }
            )
            .WithName("GetMyWalletWithdrawals")
            .WithTags(Tags.Wallet)
            .RequireAuthorization()
            .Produces<IReadOnlyList<WithdrawalDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);
}
