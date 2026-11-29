using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.AntiPhishing;

public sealed record SecuritySummaryDto(
    bool TwoFactorEnabled,
    bool AntiPhishingCodeSet,
    string? AntiPhishingCodeMasked
);

public sealed record GetSecuritySummaryQuery(Guid UserId) : IQuery<SecuritySummaryDto>;

internal sealed class GetSecuritySummaryHandler(UserManager<User> userManager)
    : IQueryHandler<GetSecuritySummaryQuery, SecuritySummaryDto>
{
    public async Task<Result<SecuritySummaryDto>> Handle(
        GetSecuritySummaryQuery query,
        CancellationToken cancellationToken
    )
    {
        var user = await userManager.FindByIdAsync(query.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var code = user.AntiPhishingCode;
        return Result.Success(
            new SecuritySummaryDto(
                user.TwoFactorEnabled,
                !string.IsNullOrWhiteSpace(code),
                Mask(code)
            )
        );
    }

    private static string? Mask(string? code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return null;
        }

        if (code.Length <= 4)
        {
            return $"{code[0]}**{code[^1]}";
        }

        return $"{code[..2]}**{code[^2..]}";
    }
}
