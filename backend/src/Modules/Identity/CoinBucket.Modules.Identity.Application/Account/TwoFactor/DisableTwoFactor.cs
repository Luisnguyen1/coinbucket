using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Auth.TwoFactor;
using CoinBucket.Modules.Identity.Application.Email;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Account.TwoFactor;

public sealed record DisableTwoFactorCommand(Guid UserId, string Password, string Code) : ICommand;

internal sealed class DisableTwoFactorValidator : AbstractValidator<DisableTwoFactorCommand>
{
    public DisableTwoFactorValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Password).NotEmpty();
        RuleFor(c => c.Code).NotEmpty().MaximumLength(32);
    }
}

internal sealed class DisableTwoFactorHandler(
    UserManager<User> userManager,
    IRefreshTokenRepository refreshTokens,
    ISessionRevocationList revocationList,
    ITotpReplayGuard replayGuard,
    IEmailSender emailSender,
    SecurityEventPublisher security,
    TimeProvider timeProvider
) : ICommandHandler<DisableTwoFactorCommand>
{
    public async Task<Result> Handle(DisableTwoFactorCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (!await userManager.CheckPasswordAsync(user, command.Password))
        {
            return IdentityErrors.InvalidPassword;
        }

        if (!await userManager.GetTwoFactorEnabledAsync(user))
        {
            return IdentityErrors.TwoFactorNotEnabled;
        }

        // Code may be a current TOTP code or an unused recovery code.
        var normalizedCode = command
            .Code.Trim()
            .Replace(" ", "", StringComparison.Ordinal)
            .Replace("-", "", StringComparison.Ordinal);
        var totpValid = false;
        var key = await userManager.GetAuthenticatorKeyAsync(user);
        // Replay guard applies to TOTP attempts (6 digits).
        var looksLikeTotp = normalizedCode.Length == 6 && normalizedCode.All(char.IsDigit);
        if (looksLikeTotp)
        {
            if (await replayGuard.TryConsumeAsync(user.Id, normalizedCode, cancellationToken))
            {
                totpValid = await userManager.VerifyTwoFactorTokenAsync(
                    user,
                    TokenOptions.DefaultAuthenticatorProvider,
                    normalizedCode
                );
            }
        }

        var recoveryValid = false;
        if (!totpValid)
        {
            var redeem = await userManager.RedeemTwoFactorRecoveryCodeAsync(user, command.Code);
            recoveryValid = redeem.Succeeded;
        }

        if (!totpValid && !recoveryValid)
        {
            await userManager.AccessFailedAsync(user);
            return IdentityErrors.InvalidTwoFactorCode;
        }

        await userManager.SetTwoFactorEnabledAsync(user, false);
        await userManager.ResetAuthenticatorKeyAsync(user);
        await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 0);

        var revokedSessionIds = await refreshTokens.RevokeAllForUserAsync(
            user.Id,
            timeProvider.GetUtcNow(),
            RevokedReason.RevokeAll,
            null,
            cancellationToken
        );
        await refreshTokens.SaveChangesAsync(cancellationToken);
        await revocationList.RevokeManyAsync(revokedSessionIds, cancellationToken);

        await security.PublishAsync(user.Id, SecurityActions.TwoFactorDisabled, user.Email, null, cancellationToken);

        try
        {
            await emailSender.SendAsync(
                user.Email!,
                "2fa-changed",
                new EmailContent(
                    "CoinBucket: Two-factor authentication disabled",
                    "Two-factor authentication was disabled on your CoinBucket account.",
                    "<p>Two-factor authentication was disabled on your CoinBucket account.</p>"
                ),
                cancellationToken
            );
        }
        catch
        {
            // best effort
        }

        return Result.Success();
    }
}
