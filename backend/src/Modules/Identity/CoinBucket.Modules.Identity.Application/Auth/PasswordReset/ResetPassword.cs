using System.Buffers.Text;
using System.Text;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.PasswordReset;

public sealed record ResetPasswordCommand(Guid UserId, string Token, string NewPassword) : ICommand;

internal sealed class ResetPasswordValidator : AbstractValidator<ResetPasswordCommand>
{
    public ResetPasswordValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Token).NotEmpty().MaximumLength(2048);
        RuleFor(c => c.NewPassword).NotEmpty().MinimumLength(8).MaximumLength(128);
    }
}

internal sealed class ResetPasswordHandler(
    UserManager<User> userManager,
    IRefreshTokenRepository refreshTokens,
    IIdentityEmails emails,
    SecurityEventPublisher security,
    TimeProvider timeProvider
) : ICommandHandler<ResetPasswordCommand>
{
    public async Task<Result> Handle(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.InvalidResetToken;
        }

        string token;
        try
        {
            token = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(command.Token));
        }
        catch (FormatException)
        {
            return IdentityErrors.InvalidResetToken;
        }

        var reset = await userManager.ResetPasswordAsync(user, token, command.NewPassword);
        if (!reset.Succeeded)
        {
            return ToError(reset);
        }

        // Resetting the password rotates the security stamp, so the stored token is spent: replaying it fails.
        await refreshTokens.RevokeAllForUserAsync(user.Id, timeProvider.GetUtcNow(), cancellationToken);
        await refreshTokens.SaveChangesAsync(cancellationToken);

        await userManager.ResetAccessFailedCountAsync(user);
        await userManager.SetLockoutEndDateAsync(user, null);

        // Proving control of the mailbox is equivalent to confirming it.
        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            await userManager.UpdateAsync(user);
        }

        await emails.SendPasswordChangedAsync(user, cancellationToken);
        await security.PublishAsync(user.Id, SecurityActions.PasswordReset, user.Email, null, cancellationToken);

        return Result.Success();
    }

    private static Error ToError(IdentityResult result) =>
        result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken))
            ? IdentityErrors.InvalidResetToken
            : new ValidationError(
                new Dictionary<string, string[]>
                {
                    ["newPassword"] = result.Errors.Select(e => e.Description).ToArray(),
                }
            );
}
