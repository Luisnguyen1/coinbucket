using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Auth.Login;
using CoinBucket.Modules.Identity.Application.Auth.TwoFactor;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.Login2Fa;

/// <summary>
/// Step 2 of a 2FA sign-in: redeems a short-lived two-factor ticket with a current TOTP code or an
/// unused recovery code, then issues the full session.
/// </summary>
public sealed record Login2FaCommand(string Ticket, string Code, string? RemoteIp = null, string? UserAgent = null)
    : ICommand<AuthResult>;

internal sealed class Login2FaValidator : AbstractValidator<Login2FaCommand>
{
    public Login2FaValidator()
    {
        RuleFor(c => c.Ticket).NotEmpty();
        RuleFor(c => c.Code).NotEmpty().MaximumLength(32);
    }
}

internal sealed class Login2FaHandler(
    UserManager<User> userManager,
    AuthSessionFactory sessions,
    IRefreshTokenRepository refreshTokens,
    ILoginAttemptRepository loginAttempts,
    ITokenService tokenService,
    ITotpReplayGuard replayGuard,
    NewDeviceLoginAlerter newDeviceAlerter,
    TimeProvider timeProvider
) : ICommandHandler<Login2FaCommand, AuthResult>
{
    public async Task<Result<AuthResult>> Handle(Login2FaCommand command, CancellationToken cancellationToken)
    {
        var userId = await tokenService.ValidateTwoFactorTicketAsync(command.Ticket);
        if (userId is null)
        {
            return IdentityErrors.InvalidTwoFactorTicket;
        }

        var user = await userManager.FindByIdAsync(userId.Value.ToString());
        if (user is null || !user.TwoFactorEnabled)
        {
            return IdentityErrors.InvalidTwoFactorTicket;
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return IdentityErrors.LockedOut;
        }

        var device = LoginHandler.DescribeDevice(command.UserAgent, command.RemoteIp);
        var now = timeProvider.GetUtcNow();
        var normalizedCode = command.Code.Trim().Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
        var looksLikeTotp = normalizedCode.Length == 6 && normalizedCode.All(char.IsDigit);
        var totpValid = false;
        if (looksLikeTotp && await replayGuard.TryConsumeAsync(user.Id, normalizedCode, cancellationToken))
        {
            totpValid = await userManager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, normalizedCode);
        }

        if (!totpValid && !await TryUseRecoveryCodeAsync(user, command.Code, now, cancellationToken))
        {
            // Count failures so brute-forcing codes trips the same lockout as password guessing.
            await userManager.AccessFailedAsync(user);
            await RecordAsync(
                user,
                device,
                command,
                success: false,
                LoginFailureReasons.InvalidTwoFactorCode,
                cancellationToken
            );
            return IdentityErrors.InvalidTwoFactorCode;
        }

        await userManager.ResetAccessFailedCountAsync(user);

        var (result, _) = sessions.Create(user, device);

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

        return result;
    }

    private async Task<bool> TryUseRecoveryCodeAsync(
        User user,
        string code,
        DateTimeOffset _,
        CancellationToken __
    )
    {
        var redeem = await userManager.RedeemTwoFactorRecoveryCodeAsync(user, code);
        return redeem.Succeeded;
    }

    private async Task RecordAsync(
        User user,
        DeviceMetadata device,
        Login2FaCommand command,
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
