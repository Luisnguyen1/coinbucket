using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Users;

/// <summary>
/// The authenticated user's profile: identity fields plus personalization preferences.
/// Preference values are lowercase invariant strings ("usd", "vi", "system") per the API contract.
/// </summary>
public sealed record UserProfileDto(
    string Email,
    bool EmailConfirmed,
    string DisplayName,
    string PreferredCurrency,
    string Language,
    string Theme,
    string TimeZone,
    DateTimeOffset CreatedAt
)
{
    public static UserProfileDto From(User user) =>
        new(
            user.Email!,
            user.EmailConfirmed,
            user.DisplayName,
            ToApiName(user.PreferredCurrency),
            ToApiName(user.Language),
            ToApiName(user.Theme),
            user.TimeZone,
            user.CreatedAt
        );

    private static string ToApiName<TEnum>(TEnum value)
        where TEnum : struct, Enum => value.ToString().ToLowerInvariant();
}

public sealed record GetUserProfileQuery(Guid UserId) : IQuery<UserProfileDto>;

internal sealed class GetUserProfileHandler(UserManager<User> userManager)
    : IQueryHandler<GetUserProfileQuery, UserProfileDto>
{
    public async Task<Result<UserProfileDto>> Handle(GetUserProfileQuery query, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(query.UserId.ToString());
        return user is null ? IdentityErrors.UserNotFound : UserProfileDto.From(user);
    }
}
