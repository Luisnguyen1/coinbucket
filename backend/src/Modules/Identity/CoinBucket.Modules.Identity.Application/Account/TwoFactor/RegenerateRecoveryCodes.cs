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

public sealed record RegenerateRecoveryCodesCommand(Guid UserId, string Password, string Code)
    : ICommand<TwoFactorEnabledDto>;

internal sealed class RegenerateRecoveryCodesValidator : AbstractValidator<RegenerateRecoveryCodesCommand>
{
    public RegenerateRecoveryCodesValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Password).NotEmpty();
        RuleFor(c => c.Code).NotEmpty().MaximumLength(32);
    }
}

internal sealed class RegenerateRecoveryCodesHandler(
    UserManager<User> userManager,
    ITotpReplayGuard replayGuard,
    IEmailSender emailSender,
    SecurityEventPublisher security
) : ICommandHandler<RegenerateRecoveryCodesCommand, TwoFactorEnabledDto>
{
    public async Task<Result<TwoFactorEnabledDto>> Handle(
        RegenerateRecoveryCodesCommand command,
        CancellationToken cancellationToken
    )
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

        var normalizedCode = command
            .Code.Trim()
            .Replace(" ", "", StringComparison.Ordinal)
            .Replace("-", "", StringComparison.Ordinal);
        var totpValid = false;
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

        var codes = await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);

        await security.PublishAsync(
            user.Id,
            SecurityActions.RecoveryCodesRegenerated,
            user.Email,
            null,
            cancellationToken
        );

        try
        {
            await emailSender.SendAsync(
                user.Email!,
                "2fa-changed",
                new EmailContent(
                    "CoinBucket: Recovery codes regenerated",
                    "New recovery codes were generated for your CoinBucket account.",
                    "<p>New recovery codes were generated for your CoinBucket account.</p>"
                ),
                cancellationToken
            );
        }
        catch
        {
            // best effort
        }

        return new TwoFactorEnabledDto(codes is null ? Array.Empty<string>() : [.. codes]);
    }
}
