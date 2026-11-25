using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Auth.Login;
using CoinBucket.Modules.Identity.Application.Email;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.LoginTwoFactor;

/// <summary>
/// Step 2 of a 2FA sign-in: redeems the short-lived challenge issued after the password with either a
/// current TOTP code or an unused recovery code, then issues the full session. A challenge is consumed
/// on success and destroyed after five rejected codes, so neither the challenge nor a recovery code can
/// be replayed.
/// </summary>
public sealed record CompleteTwoFactorLoginCommand(
    string ChallengeToken,
    string? Code = null,
    string? RecoveryCode = null,
    string? RemoteIp = null,
    string? UserAgent = null
) : ICommand<TwoFactorLoginResult>;

/// <summary>The issued session plus how many recovery codes remain when one was just spent.</summary>
public sealed record TwoFactorLoginResult(AuthResult Session, int? RecoveryCodesLeft);

internal sealed class CompleteTwoFactorLoginValidator : AbstractValidator<CompleteTwoFactorLoginCommand>
{
    public CompleteTwoFactorLoginValidator()
    {
        RuleFor(c => c.ChallengeToken).NotEmpty();
        RuleFor(c => c)
            .Must(c => string.IsNullOrWhiteSpace(c.Code) ^ string.IsNullOrWhiteSpace(c.RecoveryCode))
            .WithMessage("Provide either a TOTP code or a recovery code, not both.");
        RuleFor(c => c.Code).MaximumLength(32).When(c => !string.IsNullOrWhiteSpace(c.Code));
        RuleFor(c => c.RecoveryCode).MaximumLength(32).When(c => !string.IsNullOrWhiteSpace(c.RecoveryCode));
    }
}

internal sealed class CompleteTwoFactorLoginHandler(
    UserManager<User> userManager,
    AuthSessionFactory sessions,
    IRefreshTokenRepository refreshTokens,
    ILoginAttemptRepository loginAttempts,
    ITwoFactorChallengeStore challenges,
    ITotpReplayGuard replayGuard,
    NewDeviceLoginAlerter newDeviceAlerter,
    AccountEmailSender emails,
    SecurityEventPublisher security,
    TimeProvider timeProvider
) : ICommandHandler<CompleteTwoFactorLoginCommand, TwoFactorLoginResult>
{
    public async Task<Result<TwoFactorLoginResult>> Handle(
        CompleteTwoFactorLoginCommand command,
        CancellationToken cancellationToken
    )
    {
        var challenge = await challenges.GetAsync(command.ChallengeToken, cancellationToken);
        if (challenge is null)
        {
            return IdentityErrors.InvalidTwoFactorChallenge;
        }

        var user = await userManager.FindByIdAsync(challenge.UserId.ToString());
        if (user is null || !user.TwoFactorEnabled)
        {
            return IdentityErrors.InvalidTwoFactorChallenge;
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return IdentityErrors.LockedOut;
        }

        var device = LoginHandler.DescribeDevice(command.UserAgent, command.RemoteIp);
        var usedRecoveryCode = false;
        int? recoveryCodesLeft = null;

        var verified = false;
        if (!string.IsNullOrWhiteSpace(command.RecoveryCode))
        {
            var redeem = await userManager.RedeemTwoFactorRecoveryCodeAsync(user, command.RecoveryCode);
            verified = redeem.Succeeded;
            if (verified)
            {
                usedRecoveryCode = true;
                recoveryCodesLeft = await userManager.CountRecoveryCodesAsync(user);
            }
        }
        else
        {
            var normalized = NormalizeTotp(command.Code!);
            if (
                normalized.Length == 6
                && normalized.All(char.IsDigit)
                && await replayGuard.TryConsumeAsync(user.Id, normalized, cancellationToken)
            )
            {
                verified = await userManager.VerifyTwoFactorTokenAsync(
                    user,
                    TokenOptions.DefaultAuthenticatorProvider,
                    normalized
                );
            }
        }

        if (!verified)
        {
            // Count failures so brute-forcing codes trips the same lockout as password guessing. The
            // fifth rejection also destroys the challenge; the client must sign in again.
            var updated = await challenges.IncrementAttemptsAsync(command.ChallengeToken, cancellationToken);
            await userManager.AccessFailedAsync(user);
            await RecordAsync(
                user,
                device,
                command,
                success: false,
                LoginFailureReasons.InvalidTwoFactorCode,
                cancellationToken
            );

            if (updated is null)
            {
                return IdentityErrors.InvalidTwoFactorChallenge;
            }

            return await userManager.IsLockedOutAsync(user)
                ? IdentityErrors.LockedOut
                : IdentityErrors.InvalidTwoFactorCode;
        }

        await challenges.ConsumeAsync(command.ChallengeToken, cancellationToken);
        await userManager.ResetAccessFailedCountAsync(user);

        var (result, _) = await sessions.Create(user, device, cancellationToken);

        var seen =
            device.UserAgentFingerprint is not null
            && await loginAttempts.HasSuccessfulLoginFromDeviceAsync(
                user.Id,
                device.UserAgentFingerprint,
                cancellationToken
            );
        if (device.UserAgentFingerprint is not null && !seen)
        {
            await newDeviceAlerter.AlertAsync(user, device, cancellationToken);
        }

        await RecordAsync(user, device, command, success: true, null, cancellationToken);
        await refreshTokens.SaveChangesAsync(cancellationToken);

        await security.PublishAsync(
            user.Id,
            SecurityActions.LoginSucceeded,
            user.Email,
            new Dictionary<string, string> { ["amr"] = usedRecoveryCode ? "recovery_code" : "otp" },
            cancellationToken
        );

        if (usedRecoveryCode)
        {
            await security.PublishAsync(
                user.Id,
                SecurityActions.TwoFactorRecoveryCodeUsed,
                user.Email,
                new Dictionary<string, string> { ["recoveryCodesLeft"] = (recoveryCodesLeft ?? 0).ToString() },
                cancellationToken
            );
            await emails.SendRecoveryCodeUsedEmailAsync(user, recoveryCodesLeft ?? 0, cancellationToken);
        }

        return new TwoFactorLoginResult(result, recoveryCodesLeft);
    }

    private static string NormalizeTotp(string code) =>
        code.Trim().Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);

    private async Task RecordAsync(
        User user,
        DeviceMetadata device,
        CompleteTwoFactorLoginCommand command,
        bool success,
        string? failureReason,
        CancellationToken cancellationToken
    )
    {
        loginAttempts.Add(
            LoginAttempt.Record(
                user.Id,
                user.Email!,
                command.RemoteIp,
                device,
                command.UserAgent,
                success,
                failureReason,
                timeProvider.GetUtcNow()
            )
        );
        await loginAttempts.SaveChangesAsync(cancellationToken);
    }
}
