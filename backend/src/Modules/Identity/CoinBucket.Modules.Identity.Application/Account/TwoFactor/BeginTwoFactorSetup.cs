using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Account.TwoFactor;

public sealed record BeginTwoFactorSetupCommand(Guid UserId, string Password) : ICommand<TwoFactorSetupDto>;

public sealed record TwoFactorSetupDto(string SharedKey, string AuthenticatorUri);

internal sealed class BeginTwoFactorSetupValidator : AbstractValidator<BeginTwoFactorSetupCommand>
{
    public BeginTwoFactorSetupValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Password).NotEmpty();
    }
}

internal sealed class BeginTwoFactorSetupHandler(UserManager<User> userManager)
    : ICommandHandler<BeginTwoFactorSetupCommand, TwoFactorSetupDto>
{
    public async Task<Result<TwoFactorSetupDto>> Handle(
        BeginTwoFactorSetupCommand command,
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

        if (await userManager.GetTwoFactorEnabledAsync(user))
        {
            return IdentityErrors.TwoFactorAlreadyEnabled;
        }

        await userManager.ResetAuthenticatorKeyAsync(user);
        var key = await userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            return IdentityErrors.ProfileUpdateFailed;
        }

        var sharedKey = FormatSharedKey(key);
        var uri =
            $"otpauth://totp/CoinBucket:{Uri.EscapeDataString(user.Email!)}?secret={key}&issuer=CoinBucket&digits=6&period=30";
        return new TwoFactorSetupDto(sharedKey, uri);
    }

    private static string FormatSharedKey(string key)
    {
        // Group into 4-character chunks for readability.
        var chunks = new List<string>();
        for (var i = 0; i < key.Length; i += 4)
        {
            chunks.Add(key.Substring(i, Math.Min(4, key.Length - i)));
        }
        return string.Join(" ", chunks);
    }
}
