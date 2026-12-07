using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Contracts;

namespace CoinBucket.Modules.Kyc.Application.Limits;

public sealed record GetMyLimitsQuery(Guid UserId) : IQuery<IReadOnlyList<KycLimitUsageDto>>;

internal sealed class GetMyLimitsHandler(IKycLimitService limits)
    : IQueryHandler<GetMyLimitsQuery, IReadOnlyList<KycLimitUsageDto>>
{
    public async Task<Result<IReadOnlyList<KycLimitUsageDto>>> Handle(
        GetMyLimitsQuery query,
        CancellationToken cancellationToken
    ) => Result.Success(await limits.GetUsageAsync(query.UserId, cancellationToken));
}
