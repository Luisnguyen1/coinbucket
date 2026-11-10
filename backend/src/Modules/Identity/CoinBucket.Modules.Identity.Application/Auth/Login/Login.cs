using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.Login;

public sealed record LoginCommand(string Email, string Password) : ICommand<AuthResult>;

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
    IAuthThrottle throttle,
    IIdentityEmails emails,
    SecurityEventPublisher security,
    IPasswordHasher<User> passwordHasher
) : ICommandHandler<LoginCommand, AuthResult>
{
    private static readonly User DummyUser = User.Create("nobody@example.com", "nobody", DateTimeOffset.UnixEpoch);
    private static readonly string DummyHash = new PasswordHasher<User>().HashPassword(
        DummyUser,
        "not-a-real-password"
    );

    public async Task<Result<AuthResult>> Handle(LoginCommand command, CancellationToken cancellationToken)
    {
        var email = command.Email.Trim();

        if (!(await throttle.HitAsync("login", email, cancellationToken)).IsAllowed)
        {
            return IdentityErrors.TooManyAttempts;
        }

        var user = await userManager.FindByEmailAsync(email);
        var isLockedOut = user is not null && await userManager.IsLockedOutAsync(user);

        // Verify against a dummy hash when the account does not exist, so response time does not reveal it.
        var passwordValid = user is null
            ? passwordHasher.VerifyHashedPassword(DummyUser, DummyHash, command.Password)
                != PasswordVerificationResult.Failed
            : await userManager.CheckPasswordAsync(user, command.Password);

        if (user is null)
        {
            return IdentityErrors.InvalidCredentials;
        }

        if (!passwordValid)
        {
            if (!isLockedOut)
            {
                await userManager.AccessFailedAsync(user);
                await security.PublishAsync(user.Id, SecurityActions.LoginFailed, email, null, cancellationToken);

                if (await userManager.IsLockedOutAsync(user))
                {
                    await emails.SendAccountLockedAsync(user, cancellationToken);
                    await security.PublishAsync(
                        user.Id,
                        SecurityActions.AccountLockedOut,
                        email,
                        null,
                        cancellationToken
                    );
                }
            }

            return IdentityErrors.InvalidCredentials;
        }

        if (isLockedOut)
        {
            return IdentityErrors.LockedOut;
        }

        await userManager.ResetAccessFailedCountAsync(user);

        var (result, _) = sessions.Create(user);
        await refreshTokens.SaveChangesAsync(cancellationToken);

        await security.PublishAsync(user.Id, SecurityActions.LoginSucceeded, email, null, cancellationToken);

        return result;
    }
}
