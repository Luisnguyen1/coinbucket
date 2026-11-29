using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.AntiPhishing;

public sealed record RemoveAntiPhishingCodeCommand(Guid UserId, string Password, string? TwoFactorCode = null) : ICommand;

internal sealed class RemoveAntiPhishingCodeValidator : AbstractValidator<RemoveAntiPhishingCodeCommand>
{
    public RemoveAntiPhishingCodeValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Password).NotEmpty();
        RuleFor(c => c.TwoFactorCode).MaximumLength(32);
    }
}

internal sealed class RemoveAntiPhishingCodeHandler(
    UserManager<User> userManager,
    ITotpReplayGuard replayGuard,
    SecurityEventPublisher security,
    TimeProvider timeProvider
) : ICommandHandler<RemoveAntiPhishingCodeCommand>
{
    public async Task<Result> Handle(RemoveAntiPhishingCodeCommand command, CancellationToken cancellationToken)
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
            var code = command.TwoFactorCode?.Trim();
            if (string.IsNullOrWhiteSpace(code))
            {
                return IdentityErrors.InvalidTwoFactorCode;
            }

            if (!await replayGuard.TryConsumeAsync(user.Id, code, cancellationToken))
            {
                return IdentityErrors.InvalidTwoFactorCode;
            }

            var valid = await userManager.VerifyTwoFactorTokenAsync(
                user,
                TokenOptions.DefaultAuthenticatorProvider,
                code.Replace(" ", "", StringComparison.Ordinal)
            );
            if (!valid)
            {
                return IdentityErrors.InvalidTwoFactorCode;
            }
        }

        user.ClearAntiPhishingCode(timeProvider.GetUtcNow());
        var updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return IdentityErrors.ProfileUpdateFailed;
        }

        await security.PublishAsync(
            user.Id,
            SecurityActions.AntiPhishingChanged,
            user.Email,
            new Dictionary<string, string> { ["action"] = "removed" },
            cancellationToken
        );

        return Result.Success();
    }
}
