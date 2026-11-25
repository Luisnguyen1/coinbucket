using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Auth.Login;
using CoinBucket.Modules.Identity.Domain.Users;
using CoinBucket.Modules.Notifications.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Identity.Application.Auth.Passkeys;

/// <summary>amr claim values for passkey sign-ins (RFC 8176).</summary>
public static class PasskeyAuthenticationMethods
{
    /// <summary>Password (step 1) + passkey (step 2).</summary>
    public static readonly string[] SecondFactor = ["pwd", "webauthn"];

    /// <summary>Passwordless: the passkey alone is the authentication.</summary>
    public static readonly string[] Passwordless = ["webauthn"];
}

/// <summary>
/// Passkey as the second factor (SEC-007): assertion options for a user identified by the two-factor
/// ticket issued at password sign-in. Mirrors the TOTP login-2fa step.
/// </summary>
public sealed record CreatePasskeyLoginOptionsCommand(string Ticket) : ICommand<PasskeyAssertionOptionsDto>;

internal sealed class CreatePasskeyLoginOptionsValidator : AbstractValidator<CreatePasskeyLoginOptionsCommand>
{
    public CreatePasskeyLoginOptionsValidator()
    {
        RuleFor(c => c.Ticket).NotEmpty();
    }
}

internal sealed class CreatePasskeyLoginOptionsHandler(
    UserManager<User> userManager,
    ITwoFactorChallengeStore twoFactorChallenges,
    IPasskeyCredentialRepository passkeys,
    IPasskeyCeremony ceremony
) : ICommandHandler<CreatePasskeyLoginOptionsCommand, PasskeyAssertionOptionsDto>
{
    public async Task<Result<PasskeyAssertionOptionsDto>> Handle(
        CreatePasskeyLoginOptionsCommand command,
        CancellationToken cancellationToken
    )
    {
        var challenge = await twoFactorChallenges.GetAsync(command.Ticket, cancellationToken);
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

        var credentials = await passkeys.ListForUserAsync(user.Id, cancellationToken);
        if (credentials.Count == 0)
        {
            return IdentityErrors.PasskeyNotConfigured;
        }

        return await ceremony.BeginAssertionAsync(PasskeyCeremonyPurposes.SecondFactorLogin, user, cancellationToken);
    }
}

/// <summary>
/// Redeems a two-factor ticket with a passkey assertion and issues the full session — cookie semantics
/// identical to login-2fa. A cloned-authenticator suspicion revokes the credential and alerts the user.
/// </summary>
public sealed record VerifyPasskeyLoginCommand(
    string Ticket,
    PasskeyAssertionResponseDto AssertionResponse,
    string? RemoteIp = null,
    string? UserAgent = null
) : ICommand<AuthResult>;

internal sealed class VerifyPasskeyLoginValidator : AbstractValidator<VerifyPasskeyLoginCommand>
{
    public VerifyPasskeyLoginValidator()
    {
        RuleFor(c => c.Ticket).NotEmpty();
        RuleFor(c => c.AssertionResponse)
            .NotNull()
            .ChildRules(r =>
            {
                r.RuleFor(a => a.RawId).NotEmpty();
                r.RuleFor(a => a.Response)
                    .NotNull()
                    .ChildRules(d =>
                    {
                        d.RuleFor(x => x.AuthenticatorData).NotEmpty();
                        d.RuleFor(x => x.ClientDataJSON).NotEmpty();
                        d.RuleFor(x => x.Signature).NotEmpty();
                    });
            });
    }
}

internal sealed partial class VerifyPasskeyLoginHandler(
    UserManager<User> userManager,
    AuthSessionFactory sessions,
    IRefreshTokenRepository refreshTokens,
    ILoginAttemptRepository loginAttempts,
    ITwoFactorChallengeStore twoFactorChallenges,
    IPasskeyCredentialRepository passkeys,
    IPasskeyCeremony ceremony,
    PasskeySecurityAlerter alerter,
    IAuditLog auditLog,
    TimeProvider timeProvider,
    ILogger<VerifyPasskeyLoginHandler> logger
) : ICommandHandler<VerifyPasskeyLoginCommand, AuthResult>
{
    public async Task<Result<AuthResult>> Handle(VerifyPasskeyLoginCommand command, CancellationToken cancellationToken)
    {
        var challenge = await twoFactorChallenges.GetAsync(command.Ticket, cancellationToken);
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
            logger.AccountLockedOut(user.Id, command.RemoteIp);
            return IdentityErrors.LockedOut;
        }

        var device = LoginHandler.DescribeDevice(command.UserAgent, command.RemoteIp);
        var now = timeProvider.GetUtcNow();

        var verified = await ceremony.CompleteAssertionAsync(
            PasskeyCeremonyPurposes.SecondFactorLogin,
            command.AssertionResponse,
            cancellationToken
        );
        if (verified.IsFailure)
        {
            // Brute-forcing assertions trips the same lockout as password/code guessing.
            await userManager.AccessFailedAsync(user);
            await RecordAsync(
                user,
                device,
                command,
                false,
                LoginFailureReasons.InvalidPasskeyAssertion,
                cancellationToken
            );
            return await ChallengeErrorAsync(command.Ticket, cancellationToken);
        }

        var credential = verified.Value.Credential;
        if (credential.UserId != user.Id)
        {
            // The allow-list should make this unreachable; fail closed regardless.
            await userManager.AccessFailedAsync(user);
            await RecordAsync(
                user,
                device,
                command,
                false,
                LoginFailureReasons.InvalidPasskeyAssertion,
                cancellationToken
            );
            return await ChallengeErrorAsync(command.Ticket, cancellationToken);
        }

        if (verified.Value.CloneSuspected || credential.IsCloneSuspected(verified.Value.NewSignCount))
        {
            await twoFactorChallenges.ConsumeAsync(command.Ticket, cancellationToken);
            return await RejectClonedAsync(credential, user, device, command, now, cancellationToken);
        }

        await twoFactorChallenges.ConsumeAsync(command.Ticket, cancellationToken);
        await userManager.ResetAccessFailedCountAsync(user);
        credential.MarkUsed(verified.Value.NewSignCount, now);
        await passkeys.SaveChangesAsync(cancellationToken);

        var (result, _) = await sessions.Create(
            user,
            device,
            PasskeyAuthenticationMethods.SecondFactor,
            cancellationToken
        );
        await alerter.AlertNewDeviceAsync(user, device, cancellationToken);
        await RecordAsync(user, device, command, true, null, cancellationToken);
        await refreshTokens.SaveChangesAsync(cancellationToken);

        return result;
    }

    private async Task<Error> ChallengeErrorAsync(string ticket, CancellationToken cancellationToken)
    {
        var updated = await twoFactorChallenges.IncrementAttemptsAsync(ticket, cancellationToken);
        return updated is null ? IdentityErrors.InvalidTwoFactorChallenge : IdentityErrors.InvalidPasskeyAssertion;
    }

    private async Task<Result<AuthResult>> RejectClonedAsync(
        PasskeyCredential credential,
        User user,
        DeviceMetadata device,
        VerifyPasskeyLoginCommand command,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        await userManager.AccessFailedAsync(user);
        credential.Revoke(now);
        await passkeys.SaveChangesAsync(cancellationToken);
        await alerter.AlertCredentialRevokedAsync(
            user,
            credential,
            PasskeyRevocationReasons.CloneSuspected,
            cancellationToken
        );
        await AuditCloneAsync(credential, command.RemoteIp, command.UserAgent, cancellationToken);
        logger.PasskeyCloneSuspected(user.Id, credential.Id, command.RemoteIp);
        await RecordAsync(user, device, command, false, LoginFailureReasons.PasskeyCloneSuspected, cancellationToken);
        return IdentityErrors.PasskeyCloneSuspected;
    }

    private Task AuditCloneAsync(
        PasskeyCredential credential,
        string? remoteIp,
        string? userAgent,
        CancellationToken cancellationToken
    ) =>
        auditLog.AppendAsync(
            new AuditEntryInput(
                "Identity.PasskeyCloneSuspected",
                AuditActorType.User,
                credential.UserId,
                "PasskeyCredential",
                credential.Id,
                remoteIp,
                userAgent,
                $$"""{"revokedAt":null}""",
                $$"""{"revokedAt":"{{timeProvider.GetUtcNow():O}}"}"""
            ),
            cancellationToken
        );

    private async Task RecordAsync(
        User user,
        DeviceMetadata device,
        VerifyPasskeyLoginCommand command,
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

/// <summary>
/// Passwordless passkey options. Without an email the response carries an empty allow-list so the browser
/// offers any discoverable credential (usernameless flow); with a (registered) email it is scoped to that
/// user's credentials. Unknown emails get the same discoverable-shaped response — no account enumeration.
/// </summary>
public sealed record CreatePasskeyPasswordlessOptionsCommand(string? Email = null)
    : ICommand<PasskeyAssertionOptionsDto>;

internal sealed class CreatePasskeyPasswordlessOptionsValidator
    : AbstractValidator<CreatePasskeyPasswordlessOptionsCommand>
{
    public CreatePasskeyPasswordlessOptionsValidator()
    {
        RuleFor(c => c.Email).EmailAddress().When(c => !string.IsNullOrWhiteSpace(c.Email));
    }
}

internal sealed class CreatePasskeyPasswordlessOptionsHandler(UserManager<User> userManager, IPasskeyCeremony ceremony)
    : ICommandHandler<CreatePasskeyPasswordlessOptionsCommand, PasskeyAssertionOptionsDto>
{
    public async Task<Result<PasskeyAssertionOptionsDto>> Handle(
        CreatePasskeyPasswordlessOptionsCommand command,
        CancellationToken cancellationToken
    )
    {
        // Unknown email => null user => discoverable-shaped options, indistinguishable from the no-email call.
        var user = string.IsNullOrWhiteSpace(command.Email)
            ? null
            : await userManager.FindByEmailAsync(command.Email.Trim());
        if (user is not null && await userManager.IsLockedOutAsync(user))
        {
            // Locked accounts never get a scoped challenge; fall through to discoverable options,
            // which the verify step will reject because lockout is re-checked there.
            user = null;
        }

        return await ceremony.BeginAssertionAsync(PasskeyCeremonyPurposes.PasswordlessLogin, user, cancellationToken);
    }
}

/// <summary>
/// Passwordless sign-in: verifies a discoverable-credential assertion, resolves the account from the
/// credential's owner and issues a full session. The passkey is the authentication — the access token's
/// amr claim is ["webauthn"]. When TOTP 2FA is also enabled the passkey counts as the second factor,
/// so no further step is required. Failures are uniform for unknown users/credentials (no enumeration).
/// </summary>
public sealed record VerifyPasskeyPasswordlessCommand(
    PasskeyAssertionResponseDto AssertionResponse,
    string? RemoteIp = null,
    string? UserAgent = null
) : ICommand<AuthResult>;

internal sealed class VerifyPasskeyPasswordlessValidator : AbstractValidator<VerifyPasskeyPasswordlessCommand>
{
    public VerifyPasskeyPasswordlessValidator()
    {
        RuleFor(c => c.AssertionResponse)
            .NotNull()
            .ChildRules(r =>
            {
                r.RuleFor(a => a.RawId).NotEmpty();
                r.RuleFor(a => a.Response)
                    .NotNull()
                    .ChildRules(d =>
                    {
                        d.RuleFor(x => x.AuthenticatorData).NotEmpty();
                        d.RuleFor(x => x.ClientDataJSON).NotEmpty();
                        d.RuleFor(x => x.Signature).NotEmpty();
                    });
            });
    }
}

internal sealed partial class VerifyPasskeyPasswordlessHandler(
    UserManager<User> userManager,
    AuthSessionFactory sessions,
    IRefreshTokenRepository refreshTokens,
    ILoginAttemptRepository loginAttempts,
    IPasskeyCredentialRepository passkeys,
    IPasskeyCeremony ceremony,
    PasskeySecurityAlerter alerter,
    IAuditLog auditLog,
    TimeProvider timeProvider,
    ILogger<VerifyPasskeyPasswordlessHandler> logger
) : ICommandHandler<VerifyPasskeyPasswordlessCommand, AuthResult>
{
    public async Task<Result<AuthResult>> Handle(
        VerifyPasskeyPasswordlessCommand command,
        CancellationToken cancellationToken
    )
    {
        var device = LoginHandler.DescribeDevice(command.UserAgent, command.RemoteIp);
        var now = timeProvider.GetUtcNow();

        var verified = await ceremony.CompleteAssertionAsync(
            PasskeyCeremonyPurposes.PasswordlessLogin,
            command.AssertionResponse,
            cancellationToken
        );
        if (verified.IsFailure)
        {
            // No user id is knowable here (that is the point of usernameless), so this is only logged —
            // the response is identical for unknown credentials and bad signatures.
            logger.PasswordlessPasskeyRejected(command.RemoteIp);
            return verified.Error;
        }

        var credential = verified.Value.Credential;
        var user = await userManager.FindByIdAsync(credential.UserId.ToString());
        if (user is null)
        {
            logger.PasswordlessPasskeyRejected(command.RemoteIp);
            return IdentityErrors.InvalidPasskeyAssertion;
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            logger.AccountLockedOut(user.Id, command.RemoteIp);
            await RecordAsync(user, device, command, false, LoginFailureReasons.LockedOut, cancellationToken);
            return IdentityErrors.LockedOut;
        }

        if (verified.Value.CloneSuspected || credential.IsCloneSuspected(verified.Value.NewSignCount))
        {
            credential.Revoke(now);
            await passkeys.SaveChangesAsync(cancellationToken);
            await alerter.AlertCredentialRevokedAsync(
                user,
                credential,
                PasskeyRevocationReasons.CloneSuspected,
                cancellationToken
            );
            await auditLog.AppendAsync(
                new AuditEntryInput(
                    "Identity.PasskeyCloneSuspected",
                    AuditActorType.User,
                    user.Id,
                    "PasskeyCredential",
                    credential.Id,
                    command.RemoteIp,
                    command.UserAgent,
                    $$"""{"revokedAt":null}""",
                    $$"""{"revokedAt":"{{now:O}}"}"""
                ),
                cancellationToken
            );
            logger.PasskeyCloneSuspected(user.Id, credential.Id, command.RemoteIp);
            await RecordAsync(
                user,
                device,
                command,
                false,
                LoginFailureReasons.PasskeyCloneSuspected,
                cancellationToken
            );
            return IdentityErrors.PasskeyCloneSuspected;
        }

        await userManager.ResetAccessFailedCountAsync(user);
        credential.MarkUsed(verified.Value.NewSignCount, now);
        await passkeys.SaveChangesAsync(cancellationToken);

        var (result, _) = await sessions.Create(
            user,
            device,
            PasskeyAuthenticationMethods.Passwordless,
            cancellationToken
        );
        await alerter.AlertNewDeviceAsync(user, device, cancellationToken);
        await RecordAsync(user, device, command, true, null, cancellationToken);
        await refreshTokens.SaveChangesAsync(cancellationToken);

        return result;
    }

    private async Task RecordAsync(
        User user,
        DeviceMetadata device,
        VerifyPasskeyPasswordlessCommand command,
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

/// <summary>
/// Security audit log events for the passkey flows. No PII beyond user id and remote IP, and never a
/// challenge, public key or assertion payload.
/// </summary>
internal static partial class PasskeyLogger
{
    [LoggerMessage(
        EventId = 1108,
        Level = LogLevel.Warning,
        Message = "Passwordless passkey assertion rejected (no account context, RemoteIp = {RemoteIp})"
    )]
    public static partial void PasswordlessPasskeyRejected(this ILogger logger, string? remoteIp);

    [LoggerMessage(
        EventId = 1109,
        Level = LogLevel.Warning,
        Message = "Account locked out after repeated failed sign-in attempts (UserId = {UserId}, RemoteIp = {RemoteIp})"
    )]
    public static partial void AccountLockedOut(this ILogger logger, Guid userId, string? remoteIp);

    [LoggerMessage(
        EventId = 1110,
        Level = LogLevel.Warning,
        Message = "Passkey clone suspected: signature counter regression (UserId = {UserId}, CredentialId = {PasskeyId}, RemoteIp = {RemoteIp})"
    )]
    public static partial void PasskeyCloneSuspected(
        this ILogger logger,
        Guid userId,
        Guid passkeyId,
        string? remoteIp
    );
}

/// <summary>Why a passkey credential was revoked, carried in security notifications/audit entries.</summary>
public static class PasskeyRevocationReasons
{
    public const string CloneSuspected = "clone_suspected";
    public const string RemovedByUser = "removed_by_user";
}

/// <summary>
/// Best-effort security notifications for passkey events (SEC-007): new-device alerts mirror the password
/// flow; revocations notify in-app on the Security channel. Delivery problems are logged and swallowed —
/// an alert must never fail a sign-in.
/// </summary>
internal sealed class PasskeySecurityAlerter(
    ILoginAttemptRepository loginAttempts,
    NewDeviceLoginAlerter newDeviceAlerter,
    INotificationsApi notifications
)
{
    public async Task AlertNewDeviceAsync(User user, DeviceMetadata device, CancellationToken cancellationToken)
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

    public Task AlertCredentialRevokedAsync(
        User user,
        PasskeyCredential credential,
        string reason,
        CancellationToken cancellationToken
    )
    {
        var (title, body) =
            user.Language == UiLanguage.En
                ? (
                    "Passkey disabled",
                    $"The passkey \"{credential.Label}\" was disabled on your CoinBucket account. Reason: {reason switch
                    {
                        PasskeyRevocationReasons.CloneSuspected => "possible cloned authenticator detected",
                        _ => "removed in account settings",
                    }}. If this was not you, change your password and contact support."
                )
                : (
                    "Khóa truy cập đã bị vô hiệu hóa",
                    $"Khóa truy cập \"{credential.Label}\" trên tài khoản CoinBucket của bạn đã bị vô hiệu hóa. Lý do: {reason switch
                    {
                        PasskeyRevocationReasons.CloneSuspected => "phát hiện khả năng thiết bị xác thực bị nhân bản",
                        _ => "đã xóa trong cài đặt tài khoản",
                    }}. Nếu đây không phải là bạn, vui lòng đổi mật khẩu và liên hệ bộ phận hỗ trợ."
                );

        return notifications.NotifyUserAsync(
            new UserNotificationRequest(
                user.Id,
                "identity.passkey.revoked",
                NotificationCategory.Security,
                title,
                body,
                Data: $$"""{"reason":"{{reason}}","passkeyId":"{{credential.Id}}"}"""
            ),
            cancellationToken
        );
    }
}
