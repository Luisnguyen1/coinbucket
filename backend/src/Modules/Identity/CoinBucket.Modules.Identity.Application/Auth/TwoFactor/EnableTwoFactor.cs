using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.TwoFactor;

/// <summary>
/// Confirms 2FA enrollment (SEC-001): the user re-authenticates with the password and proves the
/// authenticator works by submitting a valid TOTP code. Ten single-use recovery codes are generated;
/// their SHA-256 hashes are stored and the plain codes are returned exactly once.
/// </summary>
public sealed record EnableTwoFactorCommand(Guid UserId, string Password, string Code) : ICommand<TwoFactorEnabledDto>;

public sealed record TwoFactorEnabledDto(IReadOnlyList<string> RecoveryCodes);

internal sealed class EnableTwoFactorValidator : AbstractValidator<EnableTwoFactorCommand>
{
    public EnableTwoFactorValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Password).NotEmpty();
        RuleFor(c => c.Code).NotEmpty().MaximumLength(32);
    }
}

internal sealed class EnableTwoFactorHandler(
    UserManager<User> userManager,
    IRecoveryCodeRepository recoveryCodes,
    TotpVerifier totp,
    TimeProvider timeProvider
) : ICommandHandler<EnableTwoFactorCommand, TwoFactorEnabledDto>
{
    public async Task<Result<TwoFactorEnabledDto>> Handle(
        EnableTwoFactorCommand command,
        CancellationToken cancellationToken
    )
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

        if (user.TwoFactorEnabled)
        {
            return IdentityErrors.TwoFactorAlreadyEnabled;
        }

        if (string.IsNullOrEmpty(user.TwoFactorSecret))
        {
            return IdentityErrors.TwoFactorNotConfigured;
        }

        if (!totp.Verify(user.TwoFactorSecret, command.Code))
        {
            return IdentityErrors.InvalidTwoFactorCode;
        }

        user.EnableTwoFactor();
        var updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return IdentityErrors.ProfileUpdateFailed;
        }

        // A previous abandoned enrollment may have left unused codes: invalidate them so only the
        // codes shown at this moment are ever redeemable.
        var now = timeProvider.GetUtcNow();
        var stale = await recoveryCodes.GetUnusedForUserAsync(user.Id, cancellationToken);
        recoveryCodes.RemoveRange(stale);

        var codes = TwoFactorCodes.GenerateRecoveryCodes();
        foreach (var code in codes)
        {
            // Hash the normalized form (what redemption compares against).
            recoveryCodes.Add(
                RecoveryCode.Issue(
                    user.Id,
                    TwoFactorCodes.HashRecoveryCode(TwoFactorCodes.NormalizeRecoveryCode(code)),
                    now
                )
            );
        }

        await recoveryCodes.SaveChangesAsync(cancellationToken);
        return new TwoFactorEnabledDto(codes);
    }
}
