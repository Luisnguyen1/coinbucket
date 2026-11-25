using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Email;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Identity.Application.Auth.Login;

/// <summary>
/// Sign-in credentials. <paramref name="RemoteIp"/> and <paramref name="UserAgent"/> are supplied by the
/// endpoint for session metadata and security audit logging only — never used for authorization decisions.
/// </summary>
public sealed record LoginCommand(string Email, string Password, string? RemoteIp = null, string? UserAgent = null)
    : ICommand<LoginOutcome>;

internal sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(c => c.Email).NotEmpty();
        RuleFor(c => c.Password).NotEmpty();
    }
}

/// <summary>
/// Step 1 of sign-in. Applies the per-account throttle, verifies email + password with lockout, and when
/// the account has TOTP 2FA enabled returns a 5-minute two-factor ticket instead of tokens; the client
/// completes sign-in via login-2fa. Every attempt is recorded to the login history (SEC-003), a lockout
/// sends one security email, and successful sign-ins from an unseen device trigger a best-effort alert.
/// </summary>
internal sealed class LoginHandler(
    UserManager<User> userManager,
    AuthSessionFactory sessions,
    IRefreshTokenRepository refreshTokens,
    ILoginAttemptRepository loginAttempts,
    ITwoFactorChallengeStore twoFactorChallenges,
    IPasskeyCredentialRepository passkeyCredentials,
    NewDeviceLoginAlerter newDeviceAlerter,
    IAuthThrottle throttle,
    AccountEmailSender emails,
    SecurityEventPublisher security,
    IPasswordHasher<User> passwordHasher,
    TimeProvider timeProvider,
    ILogger<LoginHandler> logger
) : ICommandHandler<LoginCommand, LoginOutcome>
{
    private static readonly User DummyUser = User.Create("nobody@example.com", "nobody", DateTimeOffset.UnixEpoch);
    private static readonly string DummyHash = new PasswordHasher<User>().HashPassword(
        DummyUser,
        "not-a-real-password"
    );

    public async Task<Result<LoginOutcome>> Handle(LoginCommand command, CancellationToken cancellationToken)
    {
        var email = command.Email.Trim();

        // Per-account throttle, independent of the caller's IP (ACC-005).
        if (!(await throttle.HitAsync("login", email, cancellationToken)).IsAllowed)
        {
            return IdentityErrors.TooManyAttempts;
        }

        var user = await userManager.FindByEmailAsync(email);

        // Verify against a dummy hash when the account does not exist, so response time does not reveal it.
        var passwordValid = user is null
            ? passwordHasher.VerifyHashedPassword(DummyUser, DummyHash, command.Password)
                != PasswordVerificationResult.Failed
            : await userManager.CheckPasswordAsync(user, command.Password);

        if (user is null)
        {
            return IdentityErrors.InvalidCredentials;
        }

        var device = DescribeDevice(command.UserAgent, command.RemoteIp);

        // SignInManager.CheckPasswordSignInAsync is unavailable here (Application must not reference
        // ASP.NET), so this replicates its lockout behavior with UserManager: check the lockout state,
        // verify the password, count the failure and detect when that failure triggered the lockout
        // (5 tries / 15 minutes, configured in IdentityModule).
        if (await userManager.IsLockedOutAsync(user))
        {
            logger.AccountLockedOut(user.Id, command.RemoteIp);
            await RecordAsync(user, device, command, success: false, LoginFailureReasons.LockedOut, cancellationToken);
            return IdentityErrors.LockedOut;
        }

        if (!passwordValid)
        {
            await userManager.AccessFailedAsync(user);
            await security.PublishAsync(user.Id, SecurityActions.LoginFailed, email, null, cancellationToken);

            if (await userManager.IsLockedOutAsync(user))
            {
                logger.AccountLockedOut(user.Id, command.RemoteIp);
                await emails.SendAccountLockedEmailAsync(user, cancellationToken);
                await security.PublishAsync(user.Id, SecurityActions.AccountLockedOut, email, null, cancellationToken);
                await RecordAsync(
                    user,
                    device,
                    command,
                    success: false,
                    LoginFailureReasons.LockedOut,
                    cancellationToken
                );
                return IdentityErrors.InvalidCredentials;
            }

            await RecordAsync(
                user,
                device,
                command,
                success: false,
                LoginFailureReasons.InvalidCredentials,
                cancellationToken
            );
            return IdentityErrors.InvalidCredentials;
        }

        if (user.TwoFactorEnabled)
        {
            // Do not reset the failure counter yet: the second factor still has to pass. A wrong code
            // in step 2 counts toward the same lockout as a wrong password.
            var challenge = await TwoFactorChallengeFactory.CreateAsync(
                twoFactorChallenges,
                passkeyCredentials,
                user.Id,
                cancellationToken
            );

            await RecordAsync(
                user,
                device,
                command,
                success: false,
                LoginFailureReasons.TwoFactorPending,
                cancellationToken
            );
            await security.PublishAsync(
                user.Id,
                SecurityActions.LoginTwoFactorRequired,
                email,
                null,
                cancellationToken
            );
            return LoginOutcome.Challenge(challenge);
        }

        await userManager.ResetAccessFailedCountAsync(user);

        var (result, _) = await sessions.Create(user, device, cancellationToken);
        await AlertNewDeviceAsync(user, device, cancellationToken);
        await RecordAsync(user, device, command, success: true, null, cancellationToken);
        await refreshTokens.SaveChangesAsync(cancellationToken);
        await security.PublishAsync(user.Id, SecurityActions.LoginSucceeded, email, null, cancellationToken);

        return LoginOutcome.Complete(result);
    }

    private async Task AlertNewDeviceAsync(User user, DeviceMetadata device, CancellationToken cancellationToken)
    {
        if (device.UserAgentFingerprint is null)
        {
            return;
        }

        var seen = await loginAttempts.HasSuccessfulLoginFromDeviceAsync(
            user.Id,
            device.UserAgentFingerprint,
            cancellationToken
        );
        if (!seen)
        {
            await newDeviceAlerter.AlertAsync(user, device, cancellationToken);
        }
    }

    private async Task RecordAsync(
        User user,
        DeviceMetadata device,
        LoginCommand command,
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

    internal static DeviceMetadata DescribeDevice(string? userAgent, string? remoteIp)
    {
        var info = UserAgentInfo.Parse(userAgent);
        return new DeviceMetadata(
            info.DeviceName,
            info.Browser,
            info.Os,
            remoteIp,
            UserAgentInfo.Fingerprint(userAgent)
        );
    }
}
