using CoinBucket.BuildingBlocks.Domain;

namespace CoinBucket.Modules.Identity.Domain.Users;

/// <summary>
/// One sign-in attempt against an account (SEC-003), successful or not, kept for at least 90 days
/// so users can audit their login history. Failure reasons use the stable constants in
/// <see cref="LoginFailureReasons"/> so the frontend can localize them.
/// </summary>
public sealed class LoginAttempt : Entity<Guid>
{
    // Required by EF Core.
    private LoginAttempt() { }

    private LoginAttempt(
        Guid id,
        Guid userId,
        string email,
        string? ip,
        DeviceMetadata? device,
        string? userAgent,
        bool success,
        string? failureReason,
        DateTimeOffset at
    )
        : base(id)
    {
        UserId = userId;
        Email = email;
        Ip = ip;
        DeviceName = device?.DeviceName;
        Browser = device?.Browser;
        Os = device?.Os;
        UserAgentFingerprint = device?.UserAgentFingerprint;
        UserAgent = userAgent;
        Success = success;
        FailureReason = failureReason;
        At = at;
    }

    public Guid UserId { get; private set; }

    public string Email { get; private set; } = string.Empty;

    public string? Ip { get; private set; }

    public string? DeviceName { get; private set; }

    public string? Browser { get; private set; }

    public string? Os { get; private set; }

    public string? UserAgentFingerprint { get; private set; }

    /// <summary>Raw (truncated) User-Agent string, kept for auditing.</summary>
    public string? UserAgent { get; private set; }

    public bool Success { get; private set; }

    public string? FailureReason { get; private set; }

    public DateTimeOffset At { get; private set; }

    public static LoginAttempt Record(
        Guid userId,
        string email,
        string? ip,
        DeviceMetadata? device,
        string? userAgent,
        bool success,
        string? failureReason,
        DateTimeOffset at
    ) =>
        new(
            Guid.CreateVersion7(),
            userId,
            email,
            ip,
            device,
            Truncate(userAgent, UserAgentMaxLength),
            success,
            failureReason,
            at
        );

    public const int UserAgentMaxLength = 256;
    public const int EmailMaxLength = 256;

    private static string? Truncate(string? value, int maxLength) =>
        value is null ? null
        : value.Length <= maxLength ? value
        : value[..maxLength];
}

/// <summary>Stable failure-reason codes stored on <see cref="LoginAttempt"/> rows.</summary>
public static class LoginFailureReasons
{
    public const string InvalidCredentials = "invalid_credentials";
    public const string LockedOut = "locked_out";
    public const string TwoFactorPending = "two_factor_pending";
    public const string InvalidTwoFactorCode = "invalid_two_factor_code";
    public const string InvalidPasskeyAssertion = "invalid_passkey_assertion";
    public const string PasskeyCloneSuspected = "passkey_clone_suspected";
}
