using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Identity.Application.Auth.Login;

/// <summary>
/// Sign-in credentials. <paramref name="RemoteIp"/> is supplied by the endpoint for security
/// audit logging only — never used for authorization decisions.
/// </summary>
public sealed record LoginCommand(string Email, string Password, string? RemoteIp = null) : ICommand<AuthResult>;

internal sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(c => c.Email).NotEmpty();
        RuleFor(c => c.Password).NotEmpty();
    }
}

internal sealed class LoginHandler(
    UserManager<User> userManager,
    AuthSessionFactory sessions,
    IRefreshTokenRepository refreshTokens,
    ILogger<LoginHandler> logger
) : ICommandHandler<LoginCommand, AuthResult>
{
    public async Task<Result<AuthResult>> Handle(LoginCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(command.Email.Trim());
        if (user is null)
        {
            return IdentityErrors.InvalidCredentials;
        }

        // SignInManager.CheckPasswordSignInAsync is unavailable here (Application must not reference
        // ASP.NET), so this replicates its lockout behavior with UserManager: check the lockout state,
        // verify the password, count the failure and detect when that failure triggered the lockout
        // (5 tries / 15 minutes, configured in IdentityModule).
        if (await userManager.IsLockedOutAsync(user))
        {
            logger.AccountLockedOut(user.Id, command.RemoteIp);
            return IdentityErrors.LockedOut;
        }

        if (!await userManager.CheckPasswordAsync(user, command.Password))
        {
            await userManager.AccessFailedAsync(user);

            if (await userManager.IsLockedOutAsync(user))
            {
                logger.AccountLockedOut(user.Id, command.RemoteIp);
                return IdentityErrors.LockedOut;
            }

            return IdentityErrors.InvalidCredentials;
        }

        await userManager.ResetAccessFailedCountAsync(user);

        var (result, _) = sessions.Create(user);
        await refreshTokens.SaveChangesAsync(cancellationToken);

        return result;
    }
}
