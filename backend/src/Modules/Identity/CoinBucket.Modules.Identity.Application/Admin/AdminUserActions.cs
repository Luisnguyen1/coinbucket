using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using CoinBucket.Modules.Notifications.Contracts;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Identity.Application.Admin;

/// <summary>Shared reason rules for admin user actions (ADM-002).</summary>
public static class AdminActionReasonRules
{
    public const int MinLength = 2;
    public const int MaxLength = 500;
}

/// <summary>
/// Freezes an account (ADM-002): lockout end is pushed far into the future (sign-in is blocked) and every
/// refresh token is revoked so all devices are signed out immediately. Audited with before/after state.
/// </summary>
public sealed record FreezeUserCommand(
    Guid AdminUserId,
    Guid UserId,
    string Reason,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand<AdminUserSummaryDto>;

internal sealed class FreezeUserValidator : AbstractValidator<FreezeUserCommand>
{
    public FreezeUserValidator()
    {
        RuleFor(command => command.AdminUserId).NotEmpty();
        RuleFor(command => command.UserId).NotEmpty();
        RuleFor(command => command.Reason).Length(AdminActionReasonRules.MinLength, AdminActionReasonRules.MaxLength);
        RuleFor(command => command.IpAddress).MaximumLength(64);
        RuleFor(command => command.UserAgent).MaximumLength(512);
    }
}

internal sealed partial class FreezeUserHandler(
    UserManager<User> userManager,
    IRefreshTokenRepository refreshTokens,
    ISessionRevocationList revocationList,
    IAuditLog auditLog,
    INotificationsApi notifications,
    TimeProvider timeProvider,
    ILogger<FreezeUserHandler> logger
) : ICommandHandler<FreezeUserCommand, AdminUserSummaryDto>
{
    // Far-future lockout: the account stays frozen until an explicit unfreeze by an admin.
    private static readonly TimeSpan FreezeDuration = TimeSpan.FromDays(365 * 100);

    public async Task<Result<AdminUserSummaryDto>> Handle(
        FreezeUserCommand command,
        CancellationToken cancellationToken
    )
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        // Freezing themselves would lock the admin out of the very console they need to undo it.
        if (user.Id == command.AdminUserId)
        {
            return IdentityErrors.CannotFreezeSelf;
        }

        var now = timeProvider.GetUtcNow();
        var before = AdminUserAudit.StateJson(user.LockoutEnd);
        var frozenUntil = now.Add(FreezeDuration);

        user.Freeze(frozenUntil);
        await userManager.UpdateAsync(user);
        var revokedSessionIds = await refreshTokens.RevokeAllForUserAsync(
            user.Id,
            now,
            RevokedReason.RevokeAll,
            null,
            cancellationToken
        );
        await refreshTokens.SaveChangesAsync(cancellationToken);
        await revocationList.RevokeManyAsync(revokedSessionIds, cancellationToken);

        await auditLog.AppendAsync(
            new AuditEntryInput(
                "Identity.UserFrozen",
                AuditActorType.Admin,
                command.AdminUserId,
                "User",
                user.Id,
                command.IpAddress,
                command.UserAgent,
                before,
                AdminUserAudit.StateJson(frozenUntil, command.Reason)
            ),
            cancellationToken
        );

        await NotifyFrozenAsync(user, command.Reason, cancellationToken);
        return AdminUserSummaryDto.From(user, now);
    }

    private async Task NotifyFrozenAsync(User user, string reason, CancellationToken cancellationToken)
    {
        try
        {
            var (title, body) =
                user.Language == UiLanguage.En
                    ? (
                        "Account frozen",
                        $"Your CoinBucket account has been frozen. Reason: {reason}. All active sessions have been signed out. Please contact support."
                    )
                    : (
                        "Tài khoản bị đóng băng",
                        $"Tài khoản CoinBucket của bạn đã bị đóng băng với lý do: {reason}. Tất cả phiên đăng nhập đã bị đăng xuất. Vui lòng liên hệ bộ phận hỗ trợ."
                    );

            await notifications.NotifyUserAsync(
                new UserNotificationRequest(
                    user.Id,
                    "identity.account.frozen",
                    NotificationCategory.Security,
                    title,
                    body
                ),
                cancellationToken
            );
        }
        catch (Exception ex)
        {
            // The freeze has already been applied and audited; a delivery hiccup must not undo it.
            LogNotificationFailed(user.Id, ex.Message);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Failed to notify user {UserId} about the account freeze: {Error}"
    )]
    private partial void LogNotificationFailed(Guid userId, string error);
}

/// <summary>Lifts an admin freeze: clears the lockout so the account can sign in again. Audited.</summary>
public sealed record UnfreezeUserCommand(
    Guid AdminUserId,
    Guid UserId,
    string Reason,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand<AdminUserSummaryDto>;

internal sealed class UnfreezeUserValidator : AbstractValidator<UnfreezeUserCommand>
{
    public UnfreezeUserValidator()
    {
        RuleFor(command => command.AdminUserId).NotEmpty();
        RuleFor(command => command.UserId).NotEmpty();
        RuleFor(command => command.Reason).Length(AdminActionReasonRules.MinLength, AdminActionReasonRules.MaxLength);
        RuleFor(command => command.IpAddress).MaximumLength(64);
        RuleFor(command => command.UserAgent).MaximumLength(512);
    }
}

internal sealed partial class UnfreezeUserHandler(
    UserManager<User> userManager,
    IAuditLog auditLog,
    INotificationsApi notifications,
    TimeProvider timeProvider,
    ILogger<UnfreezeUserHandler> logger
) : ICommandHandler<UnfreezeUserCommand, AdminUserSummaryDto>
{
    public async Task<Result<AdminUserSummaryDto>> Handle(
        UnfreezeUserCommand command,
        CancellationToken cancellationToken
    )
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var now = timeProvider.GetUtcNow();
        var before = AdminUserAudit.StateJson(user.LockoutEnd);

        user.Unfreeze();
        await userManager.UpdateAsync(user);

        await auditLog.AppendAsync(
            new AuditEntryInput(
                "Identity.UserUnfrozen",
                AuditActorType.Admin,
                command.AdminUserId,
                "User",
                user.Id,
                command.IpAddress,
                command.UserAgent,
                before,
                AdminUserAudit.StateJson(null, command.Reason)
            ),
            cancellationToken
        );

        await NotifyUnfrozenAsync(user, cancellationToken);
        return AdminUserSummaryDto.From(user, now);
    }

    private async Task NotifyUnfrozenAsync(User user, CancellationToken cancellationToken)
    {
        try
        {
            var (title, body) =
                user.Language == UiLanguage.En
                    ? ("Account unfrozen", "Your CoinBucket account has been unfrozen. You can sign in again.")
                    : (
                        "Tài khoản đã được mở băng",
                        "Tài khoản CoinBucket của bạn đã được mở băng. Bạn có thể đăng nhập lại."
                    );

            await notifications.NotifyUserAsync(
                new UserNotificationRequest(
                    user.Id,
                    "identity.account.unfrozen",
                    NotificationCategory.Security,
                    title,
                    body
                ),
                cancellationToken
            );
        }
        catch (Exception ex)
        {
            LogNotificationFailed(user.Id, ex.Message);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Failed to notify user {UserId} about the account unfreeze: {Error}"
    )]
    private partial void LogNotificationFailed(Guid userId, string error);
}

/// <summary>"Sign out everywhere" applied by an admin: revokes every refresh token. Audited (ADM-002).</summary>
public sealed record ForceLogoutUserCommand(
    Guid AdminUserId,
    Guid UserId,
    string? Reason = null,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand<AdminUserSummaryDto>;

internal sealed class ForceLogoutUserValidator : AbstractValidator<ForceLogoutUserCommand>
{
    public ForceLogoutUserValidator()
    {
        RuleFor(command => command.AdminUserId).NotEmpty();
        RuleFor(command => command.UserId).NotEmpty();
        RuleFor(command => command.Reason).MaximumLength(AdminActionReasonRules.MaxLength);
        RuleFor(command => command.IpAddress).MaximumLength(64);
        RuleFor(command => command.UserAgent).MaximumLength(512);
    }
}

internal sealed class ForceLogoutUserHandler(
    UserManager<User> userManager,
    IRefreshTokenRepository refreshTokens,
    ISessionRevocationList revocationList,
    IAuditLog auditLog,
    TimeProvider timeProvider
) : ICommandHandler<ForceLogoutUserCommand, AdminUserSummaryDto>
{
    public async Task<Result<AdminUserSummaryDto>> Handle(
        ForceLogoutUserCommand command,
        CancellationToken cancellationToken
    )
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var now = timeProvider.GetUtcNow();
        var revokedSessionIds = await refreshTokens.RevokeAllForUserAsync(
            user.Id,
            now,
            RevokedReason.RevokeAll,
            null,
            cancellationToken
        );
        await refreshTokens.SaveChangesAsync(cancellationToken);
        await revocationList.RevokeManyAsync(revokedSessionIds, cancellationToken);

        await auditLog.AppendAsync(
            new AuditEntryInput(
                "Identity.UserForceLogout",
                AuditActorType.Admin,
                command.AdminUserId,
                "User",
                user.Id,
                command.IpAddress,
                command.UserAgent,
                AdminUserAudit.SessionsJson(null),
                AdminUserAudit.SessionsJson(command.Reason)
            ),
            cancellationToken
        );

        return AdminUserSummaryDto.From(user, now);
    }
}

/// <summary>Builds the compact before/after JSON documents for admin user-action audit entries.</summary>
internal static class AdminUserAudit
{
    public static string StateJson(DateTimeOffset? lockoutEnd, string? reason = null) =>
        "{\"lockoutEnd\":"
        + (lockoutEnd.HasValue ? $"\"{lockoutEnd.Value:O}\"" : "null")
        + (reason is null ? "" : $",\"reason\":\"{Escape(reason)}\"")
        + "}";

    public static string SessionsJson(string? reason) =>
        reason is null ? "{\"activeSessions\":0}" : $"{{\"activeSessions\":0,\"reason\":\"{Escape(reason)}\"}}";

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
