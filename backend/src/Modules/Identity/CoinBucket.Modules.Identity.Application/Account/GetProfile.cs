using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Account;

public sealed record GetProfileQuery(Guid UserId) : IQuery<ProfileDto>;

internal sealed class GetProfileHandler(UserManager<User> userManager) : IQueryHandler<GetProfileQuery, ProfileDto>
{
    public async Task<Result<ProfileDto>> Handle(GetProfileQuery query, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(query.UserId.ToString());
        return user is null ? IdentityErrors.UserNotFound : ProfileDto.From(user);
    }
}
