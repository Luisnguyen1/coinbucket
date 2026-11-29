using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Email;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

internal sealed class NotMeService(
    UserManager<User> userManager,
    IRefreshTokenRepository refreshTokens,
    ISessionRevocationList revocationList,
    IDataProtectionProvider dataProtectionProvider,
    IConnectionMultiplexer redis,
    AccountEmailSender emails,
    SecurityEventPublisher security,
    IOptions<EmailOptions> emailOptions,
    TimeProvider timeProvider
) : INotMeService
{
    public string CreateToken(Guid userId, Guid sessionId)
    {
        var protector = dataProtectionProvider.CreateProtector("Identity.NotMe.v1").ToTimeLimitedDataProtector();
        var jti = Guid.NewGuid().ToString("N");
        var payload = $"{userId:N}|{sessionId:N}|{jti}";
        var token = protector.Protect(payload, TimeSpan.FromDays(7));
        var frontend = emailOptions.Value.FrontendBaseUrl.TrimEnd('/');
        return $"{frontend}/security/not-me?token={Uri.EscapeDataString(token)}";
    }

    public async Task<Result> ReportAsync(string token, CancellationToken cancellationToken)
    {
        try
        {
            var protector = dataProtectionProvider.CreateProtector("Identity.NotMe.v1").ToTimeLimitedDataProtector();
            var payload = protector.Unprotect(token);
            var parts = payload.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length != 3 || !Guid.TryParse(parts[0], out var userId) || !Guid.TryParse(parts[1], out _))
            {
                return Result.Success();
            }

            var jti = parts[2];
            var db = redis.GetDatabase();
            var key = $"coinbucket:not-me:{jti}";
            var set = await db.StringSetAsync(key, "1", TimeSpan.FromDays(7), When.NotExists);
            if (!set)
            {
                return Result.Success();
            }

            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user is null)
            {
                return Result.Success();
            }

            var now = timeProvider.GetUtcNow();
            var revokedSessionIds = await refreshTokens.RevokeAllForUserAsync(
                userId,
                now,
                RevokedReason.NotMe,
                exceptSessionId: null,
                cancellationToken
            );
            await refreshTokens.SaveChangesAsync(cancellationToken);

            if (revokedSessionIds.Count > 0)
            {
                await revocationList.RevokeManyAsync(revokedSessionIds, cancellationToken);
            }

            await userManager.UpdateSecurityStampAsync(user);
            await emails.SendPasswordResetEmailAsync(user, cancellationToken);
            await security.PublishAsync(
                userId,
                SecurityActions.LoginReportedNotMe,
                user.Email,
                null,
                cancellationToken
            );
        }
        catch
        {
            // Spec: always return 204.
        }

        return Result.Success();
    }
}
