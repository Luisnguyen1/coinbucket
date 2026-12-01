using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Auth;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Account;

public sealed record ChangePasswordCommand(Guid UserId, string CurrentPassword, string NewPassword)
    : ICommand<AuthResult>;

internal sealed class ChangePasswordValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(c => c.NewPassword).NotEmpty().MinimumLength(12).MaximumLength(128);
    }
}

internal sealed class ChangePasswordHandler(
    UserManager<User> userManager,
    IRefreshTokenRepository refreshTokens,
    ISessionRevocationList revocationList,
    AuthSessionFactory sessions,
    SecurityEventPublisher security,
    TimeProvider timeProvider
) : ICommandHandler<ChangePasswordCommand, AuthResult>
{
    public async Task<Result<AuthResult>> Handle(ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var changed = await userManager.ChangePasswordAsync(user, command.CurrentPassword, command.NewPassword);
        if (!changed.Succeeded)
        {
            return ToError(changed);
        }

        // Every existing session is invalidated; the caller gets a fresh one below so it stays signed in.
        var revokedSessionIds = await refreshTokens.RevokeAllForUserAsync(
            user.Id,
            timeProvider.GetUtcNow(),
            RevokedReason.PasswordReset,
            null,
            cancellationToken
        );
        var (result, _) = await sessions.Create(user, cancellationToken: cancellationToken);
        await refreshTokens.SaveChangesAsync(cancellationToken);
        await revocationList.RevokeManyAsync(revokedSessionIds, cancellationToken);

        await security.PublishAsync(user.Id, SecurityActions.PasswordChanged, user.Email, null, cancellationToken);

        return result;
    }

    private static Error ToError(IdentityResult result) =>
        result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch))
            ? IdentityErrors.InvalidPassword
            : new ValidationError(
                new Dictionary<string, string[]>
                {
                    ["newPassword"] = result.Errors.Select(e => e.Description).ToArray(),
                }
            );
}
