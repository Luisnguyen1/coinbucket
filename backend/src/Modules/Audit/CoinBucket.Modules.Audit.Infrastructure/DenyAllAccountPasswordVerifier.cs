using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.Modules.Audit.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Audit.Infrastructure;

/// <summary>
/// Deny-by-default <see cref="IAccountPasswordVerifier"/> (AUD-003). The Audit module must not verify
/// passwords itself (Identity owns credentials and its Contracts expose no password check yet), so until
/// the orchestrator wires a real verifier — via an <c>IIdentityApi.VerifyPasswordAsync</c> Contracts
/// method or an adapter around Identity's UserManager — account closure returns
/// <c>Audit.PasswordMismatch</c> instead of silently skipping the check.
/// </summary>
internal sealed partial class DenyAllAccountPasswordVerifier(ILogger<DenyAllAccountPasswordVerifier> logger)
    : IAccountPasswordVerifier
{
    public Task<bool> VerifyAsync(Guid userId, string password, CancellationToken cancellationToken = default)
    {
        LogDenied(logger, userId);
        return Task.FromResult(false);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Account closure denied for user {UserId}: no password verifier is wired (orchestrator TODO: wire Identity's password check)"
    )]
    private static partial void LogDenied(ILogger logger, Guid userId);
}
