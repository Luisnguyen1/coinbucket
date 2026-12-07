using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Kyc.Application.Limits;

/// <summary>One admin-editable tier cap (KYC-003). <see cref="MaxAmountUsd"/> is an invariant string; null = unlimited.</summary>
public sealed record TierLimitDto(
    string Tier,
    string Operation,
    string Period,
    string? MaxAmountUsd,
    DateTimeOffset UpdatedAt,
    Guid? UpdatedBy
);

public sealed record GetTierLimitsQuery : IQuery<IReadOnlyList<TierLimitDto>>;

internal sealed class GetTierLimitsHandler(IKycLimitService limits)
    : IQueryHandler<GetTierLimitsQuery, IReadOnlyList<TierLimitDto>>
{
    public async Task<Result<IReadOnlyList<TierLimitDto>>> Handle(
        GetTierLimitsQuery query,
        CancellationToken cancellationToken
    ) => Result.Success(await limits.GetTierLimitsAsync(cancellationToken));
}
