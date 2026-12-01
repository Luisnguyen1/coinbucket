using CoinBucket.BuildingBlocks.Application.Events;

namespace CoinBucket.Modules.Identity.Contracts;

/// <summary>Security-relevant identity action. Consumed later by the audit log (AUD-001).</summary>
public sealed record IdentitySecurityEventIntegrationEvent(
    Guid Id,
    DateTimeOffset OccurredAt,
    Guid? UserId,
    string Action,
    string? IpAddress,
    string? UserAgent,
    IReadOnlyDictionary<string, string>? Data
) : IIntegrationEvent;

public static class SecurityActions
{
    public const string LoginSucceeded = "identity.login.succeeded";
    public const string LoginFailed = "identity.login.failed";
    public const string LoginTwoFactorRequired = "identity.login.2fa_required";
    public const string TwoFactorRecoveryCodeUsed = "identity.2fa.recovery_code_used";
    public const string AccountLockedOut = "identity.account.locked_out";
    public const string PasswordReset = "identity.password.reset";
    public const string PasswordChanged = "identity.password.changed";
    public const string ExternalLoginLinked = "identity.external_login.linked";
    public const string ExternalLoginUnlinked = "identity.external_login.unlinked";
    public const string ExternalLoginSucceeded = "identity.external_login.login";
    public const string TwoFactorEnabled = "identity.2fa.enabled";
    public const string TwoFactorDisabled = "identity.2fa.disabled";
    public const string RecoveryCodesRegenerated = "identity.2fa.recovery_codes_regenerated";
    public const string SessionRevoked = "identity.session.revoked";
    public const string SessionRevokedAll = "identity.session.revoked_all";
    public const string LoginReportedNotMe = "identity.login.reported_not_me";
    public const string AntiPhishingChanged = "identity.anti_phishing.changed";
    public const string ApiKeyCreated = "identity.api_key.created";
    public const string ApiKeyUpdated = "identity.api_key.updated";
    public const string ApiKeyRevoked = "identity.api_key.revoked";
}
