using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Abstractions;

/// <summary>Builds absolute links that point at the SPA.</summary>
public interface IIdentityLinkBuilder
{
    string EmailVerification(Guid userId, string token);

    string PasswordReset(Guid userId, string token);

    string Login();
}

/// <summary>Sends the identity lifecycle emails. Kept as an interface so Notifications can take over later.</summary>
public interface IIdentityEmails
{
    Task SendEmailVerificationAsync(User user, string link, CancellationToken cancellationToken);

    Task SendAccountLockedAsync(User user, CancellationToken cancellationToken);

    Task SendAccountExistsAsync(User user, CancellationToken cancellationToken);

    Task SendPasswordResetAsync(User user, string link, CancellationToken cancellationToken);

    Task SendPasswordChangedAsync(User user, CancellationToken cancellationToken);
}

/// <summary>Per-user limits for resending verification email: once per 60 seconds and 5 times per day.</summary>
public interface IVerificationEmailLimiter
{
    Task<bool> TryAcquireAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);
}
