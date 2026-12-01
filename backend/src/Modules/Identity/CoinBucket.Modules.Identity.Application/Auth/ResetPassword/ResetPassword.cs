using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.ResetPassword;

public sealed record ResetPasswordCommand(Guid UserId, string Token, string NewPassword) : ICommand;

internal sealed class ResetPasswordValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Token).NotEmpty().MaximumLength(4096);
        RuleFor(c => c.NewPassword).NotEmpty().MinimumLength(12).MaximumLength(128);
    }
}

/// <summary>
/// Completes the password reset flow: consumes the single-use token, changes the password and
/// revokes every refresh token family of the account. The client gets no new tokens and must sign
/// in again with the new password.
/// </summary>
internal sealed class ResetPasswordHandler(
    UserManager<User> userManager,
    IRefreshTokenRepository refreshTokens,
    ISessionRevocationList revocationList,
    IBreachedPasswordChecker breachedPasswords,
    TimeProvider timeProvider
) : ICommandHandler<ResetPasswordCommand>
{
    public async Task<Result> Handle(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            // Do not leak whether the user id exists.
            return IdentityErrors.InvalidToken;
        }

        // k-anonymity HIBP check (SEC-006). Fails open on network errors so offline dev works.
        if (await breachedPasswords.IsBreachedAsync(command.NewPassword, cancellationToken))
        {
            return IdentityErrors.PasswordBreached;
        }

        var result = await userManager.ResetPasswordAsync(user, command.Token, command.NewPassword);
        if (!result.Succeeded)
        {
            // Expired/used token or rejected password: one generic error, no details.
            return IdentityErrors.InvalidToken;
        }

        // Rotating the security stamp makes the token single-use (a replayed token no longer
        // validates) and invalidates every other outstanding token for this account.
        await userManager.UpdateSecurityStampAsync(user);

        // A reset means the old credential may be compromised: kill every session.
        var now = timeProvider.GetUtcNow();
        var revokedSessionIds = await refreshTokens.RevokeAllForUserAsync(
            user.Id,
            now,
            RevokedReason.PasswordReset,
            null,
            cancellationToken
        );
        await refreshTokens.SaveChangesAsync(cancellationToken);
        await revocationList.RevokeManyAsync(revokedSessionIds, cancellationToken);

        return Result.Success();
    }
}
