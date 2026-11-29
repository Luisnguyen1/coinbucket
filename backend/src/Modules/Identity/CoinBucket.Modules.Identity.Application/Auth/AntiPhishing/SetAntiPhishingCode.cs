using System.Text.RegularExpressions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.AntiPhishing;

/// <summary>Sets or replaces the anti-phishing code (SEC-004). Requires password and TOTP if 2FA enabled.</summary>
public sealed record SetAntiPhishingCodeCommand(Guid UserId, string Code, string Password, string? TwoFactorCode = null)
    : ICommand;

internal sealed partial class SetAntiPhishingCodeValidator : AbstractValidator<SetAntiPhishingCodeCommand>
{
    public SetAntiPhishingCodeValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Password).NotEmpty();
        RuleFor(c => c.Code)
            .NotEmpty()
            .Must(c =>
            {
                var trimmed = c.Trim();
                return trimmed.Length is >= User.AntiPhishingCodeMinLength and <= User.AntiPhishingCodeMaxLength
                    && CodeRegex().IsMatch(trimmed);
            })
            .WithMessage("Anti-phishing code must be 4-20 chars and contain only letters, digits, _ or -.");
        RuleFor(c => c.TwoFactorCode).MaximumLength(32);
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{4,20}$", RegexOptions.CultureInvariant)]
    private static partial Regex CodeRegex();
}

internal sealed class SetAntiPhishingCodeHandler(
    UserManager<User> userManager,
    ITotpReplayGuard replayGuard,
    SecurityEventPublisher security,
    TimeProvider timeProvider
) : ICommandHandler<SetAntiPhishingCodeCommand>
{
    public async Task<Result> Handle(SetAntiPhishingCodeCommand command, CancellationToken cancellationToken)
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

        if (user.TwoFactorEnabled)
        {
            var code = command.TwoFactorCode?.Trim();
            if (string.IsNullOrWhiteSpace(code))
            {
                return IdentityErrors.InvalidTwoFactorCode;
            }

            if (!await replayGuard.TryConsumeAsync(user.Id, code, cancellationToken))
            {
                return IdentityErrors.InvalidTwoFactorCode;
            }

            var valid = await userManager.VerifyTwoFactorTokenAsync(
                user,
                TokenOptions.DefaultAuthenticatorProvider,
                code.Replace(" ", "", StringComparison.Ordinal)
            );
            if (!valid)
            {
                return IdentityErrors.InvalidTwoFactorCode;
            }
        }

        var trimmed = command.Code.Trim();
        var emailLocal = user.Email?.Split('@', 2)[0];
        if (!string.IsNullOrWhiteSpace(emailLocal)
            && trimmed.Contains(emailLocal, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Failure(
                "Identity.AntiPhishingCodeInvalid",
                "Anti-phishing code must not contain your email local-part."
            );
        }

        user.SetAntiPhishingCode(trimmed, timeProvider.GetUtcNow());
        var updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return IdentityErrors.ProfileUpdateFailed;
        }

        await security.PublishAsync(
            user.Id,
            SecurityActions.AntiPhishingChanged,
            user.Email,
            new Dictionary<string, string> { ["action"] = "set" },
            cancellationToken
        );

        return Result.Success();
    }
}
