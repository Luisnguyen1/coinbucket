using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain.Profiles;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Profiles;

public sealed record KycProfileDto(
    Guid UserId,
    int Tier,
    string Status,
    string? ProviderReference,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? DecidedAt,
    string? RejectionReason,
    DateTimeOffset? RecheckDueAt
)
{
    public static KycProfileDto From(KycProfile profile) =>
        new(
            profile.UserId,
            (int)profile.Tier,
            profile.Status.ToWireForm(),
            profile.ProviderReference,
            profile.SubmittedAt,
            profile.DecidedAt,
            profile.RejectionReason,
            profile.RecheckDueAt
        );
}

public sealed record GetMyKycProfileQuery(Guid UserId) : IQuery<KycProfileDto>;

internal sealed class GetMyKycProfileHandler(IKycDbContext db) : IQueryHandler<GetMyKycProfileQuery, KycProfileDto>
{
    public async Task<Result<KycProfileDto>> Handle(GetMyKycProfileQuery query, CancellationToken cancellationToken)
    {
        var profile = await db
            .KycProfiles.AsNoTracking()
            .SingleOrDefaultAsync(p => p.UserId == query.UserId, cancellationToken);

        // No profile yet is not an error: the user is simply at Tier 0 / status "none".
        return profile is null
            ? new KycProfileDto(query.UserId, 0, KycStatus.None.ToWireForm(), null, null, null, null, null)
            : KycProfileDto.From(profile);
    }
}
