using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Auth;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Users;

public sealed record GetCurrentUserQuery(Guid UserId) : IQuery<UserDto>;

internal sealed class GetCurrentUserHandler(UserManager<User> userManager) : IQueryHandler<GetCurrentUserQuery, UserDto>
{
    public async Task<Result<UserDto>> Handle(GetCurrentUserQuery query, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(query.UserId.ToString());
        return user is null ? IdentityErrors.UserNotFound : UserDto.From(user);
    }
}
