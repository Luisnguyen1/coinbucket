using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Email;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Account.TwoFactor;

public sealed record EnableTwoFactorCommand(Guid UserId, string Code) : ICommand<TwoFactorEnabledDto>;

public sealed record TwoFactorEnabledDto(IReadOnlyList<string> RecoveryCodes);

internal sealed class EnableTwoFactorValidator : AbstractValidator<EnableTwoFactorCommand>
{
    public EnableTwoFactorValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Code).NotEmpty().MaximumLength(32);
    }
}

internal sealed class EnableTwoFactorHandler(
    UserManager<User> userManager,
    ITotpReplayGuard replayGuard,
    IEmailSender emailSender,
    SecurityEventPublisher security
) : ICommandHandler<EnableTwoFactorCommand, TwoFactorEnabledDto>
{
    public async Task<Result<TwoFactorEnabledDto>> Handle(
        EnableTwoFactorCommand command,
        CancellationToken cancellationToken
    )
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (await userManager.GetTwoFactorEnabledAsync(user))
        {
            return IdentityErrors.TwoFactorAlreadyEnabled;
        }

        var key = await userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            return IdentityErrors.TwoFactorNotConfigured;
        }

        // Anti-replay.
        if (!await replayGuard.TryConsumeAsync(user.Id, command.Code, cancellationToken))
        {
            return IdentityErrors.InvalidTwoFactorCode;
        }

        if (
            !await userManager.VerifyTwoFactorTokenAsync(
                user,
                TokenOptions.DefaultAuthenticatorProvider,
                command.Code.Trim()
            )
        )
        {
            await userManager.AccessFailedAsync(user);
            return IdentityErrors.InvalidTwoFactorCode;
        }

        await userManager.SetTwoFactorEnabledAsync(user, true);
        var codes = await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);

        await security.PublishAsync(user.Id, SecurityActions.TwoFactorEnabled, user.Email, null, cancellationToken);

        // Best-effort notification email.
        try
        {
            await emailSender.SendAsync(
                user.Email!,
                "2fa-changed",
                new EmailContent(
                    "CoinBucket: Two-factor authentication enabled",
                    "Two-factor authentication was enabled on your CoinBucket account.",
                    "<p>Two-factor authentication was enabled on your CoinBucket account.</p>"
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
