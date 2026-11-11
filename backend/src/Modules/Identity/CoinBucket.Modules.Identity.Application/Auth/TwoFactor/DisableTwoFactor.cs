using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.TwoFactor;

/// <summary>
/// Turns 2FA off (SEC-001): requires the password plus a current TOTP code (or one unused recovery
/// code, so a lost authenticator does not lock the user out of disabling). The stored secret is
/// cleared and all remaining unused recovery codes are invalidated.
/// </summary>
public sealed record DisableTwoFactorCommand(Guid UserId, string Password, string Code) : ICommand;

internal sealed class DisableTwoFactorValidator : AbstractValidator<DisableTwoFactorCommand>
{
    public DisableTwoFactorValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Password).NotEmpty();
        RuleFor(c => c.Code).NotEmpty().MaximumLength(32);
    }
}

internal sealed class DisableTwoFactorHandler(
    UserManager<User> userManager,
    IRecoveryCodeRepository recoveryCodes,
    TotpVerifier totp,
    TimeProvider timeProvider
) : ICommandHandler<DisableTwoFactorCommand>
{
    public async Task<Result> Handle(DisableTwoFactorCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (!await userManager.CheckPasswordAsync(user, command.Password))
        {
            return IdentityErrors.InvalidPassword;
        }

        if (!user.TwoFactorEnabled)
        {
            return IdentityErrors.TwoFactorNotEnabled;
        }

        // A current TOTP code is required; one unused recovery code is accepted as the fallback so a
        // lost authenticator does not lock the user out of disabling 2FA.
        var totpValid = totp.Verify(user.TwoFactorSecret, command.Code);
        var unused = await recoveryCodes.GetUnusedForUserAsync(user.Id, cancellationToken);
        var normalized = TwoFactorCodes.NormalizeRecoveryCode(command.Code);
        var match = unused.FirstOrDefault(c => c.CodeHash == TwoFactorCodes.HashRecoveryCode(normalized));

        if (!totpValid && match is null)
        {
            return IdentityErrors.InvalidTwoFactorCode;
        }

        user.DisableTwoFactor();
        var updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return IdentityErrors.ProfileUpdateFailed;
        }

        if (match is not null)
        {
            match.MarkUsed(timeProvider.GetUtcNow());
        }

        recoveryCodes.RemoveRange(unused.Where(c => c != match));
        await recoveryCodes.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
