using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.TwoFactor;

/// <summary>The client's 2FA indicator survives a page refresh: /login only implies it from the challenge step.</summary>
public sealed record GetTwoFactorStatusQuery(Guid UserId) : IQuery<TwoFactorStatusDto>;

public sealed record TwoFactorStatusDto(bool Enabled);

internal sealed class GetTwoFactorStatusHandler(UserManager<User> userManager)
    : IQueryHandler<GetTwoFactorStatusQuery, TwoFactorStatusDto>
{
    public async Task<Result<TwoFactorStatusDto>> Handle(
        GetTwoFactorStatusQuery query,
        CancellationToken cancellationToken
    )
    {
        var user = await userManager.FindByIdAsync(query.UserId.ToString());
        return user is null
            ? IdentityErrors.UserNotFound
            : new TwoFactorStatusDto(await userManager.GetTwoFactorEnabledAsync(user));
    }
}
