using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Auth.TwoFactor;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.Modules.Identity.Application.Auth.TwoFactor;

/// <summary>
/// Starts 2FA enrollment (SEC-001): re-authenticates with the password, generates a TOTP secret and
/// stores it in the unconfirmed state. The account stays unprotected until <c>EnableTwoFactor</c>
/// confirms with a valid code.
/// </summary>
public sealed record SetupTwoFactorCommand(Guid UserId, string Password) : ICommand<TwoFactorSetupDto>;

public sealed record TwoFactorSetupDto(string OtpauthUri);

internal sealed class SetupTwoFactorValidator : AbstractValidator<SetupTwoFactorCommand>
{
    public SetupTwoFactorValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Password).NotEmpty();
    }
}

internal sealed class SetupTwoFactorHandler(
    UserManager<User> userManager,
    [FromKeyedServices(SecretPurposes.Totp)] ISecretProtector protector
) : ICommandHandler<SetupTwoFactorCommand, TwoFactorSetupDto>
{
    public async Task<Result<TwoFactorSetupDto>> Handle(
        SetupTwoFactorCommand command,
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

        var secret = TwoFactorCodes.GenerateSecret();
        user.SetTwoFactorSecret(protector.Protect(secret));
        var updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return IdentityErrors.ProfileUpdateFailed;
        }

        return new TwoFactorSetupDto(TwoFactorCodes.BuildOtpauthUri(secret, user.Email!));
    }
}
