using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Account.TwoFactor;

public sealed record GetTwoFactorStatusQuery(Guid UserId) : IQuery<TwoFactorStatusDto>;

public sealed record TwoFactorStatusDto(bool Enabled, int RecoveryCodesLeft);

internal sealed class GetTwoFactorStatusHandler(UserManager<User> userManager)
    : IQueryHandler<GetTwoFactorStatusQuery, TwoFactorStatusDto>
{
    public async Task<Result<TwoFactorStatusDto>> Handle(
        GetTwoFactorStatusQuery query,
        CancellationToken cancellationToken
    )
    {
        var user = await userManager.FindByIdAsync(query.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var enabled = await userManager.GetTwoFactorEnabledAsync(user);
        var left = enabled ? await userManager.CountRecoveryCodesAsync(user) : 0;
        return new TwoFactorStatusDto(enabled, left);
    }
}
