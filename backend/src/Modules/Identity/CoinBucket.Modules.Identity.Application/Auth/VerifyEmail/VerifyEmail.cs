using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.VerifyEmail;

public sealed record VerifyEmailCommand(Guid UserId, string Token) : ICommand;

internal sealed class VerifyEmailValidator : AbstractValidator<VerifyEmailCommand>
{
    public VerifyEmailValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Token).NotEmpty().MaximumLength(4096);
    }
}

internal sealed class VerifyEmailHandler(UserManager<User> userManager, IEventBus eventBus, TimeProvider timeProvider)
    : ICommandHandler<VerifyEmailCommand>
{
    public async Task<Result> Handle(VerifyEmailCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        // Idempotent: confirming an already-confirmed address is a success, not an error.
        if (user.EmailConfirmed)
        {
            return Result.Success();
        }

        var result = await userManager.ConfirmEmailAsync(user, command.Token);
        if (!result.Succeeded)
        {
            return IdentityErrors.InvalidToken;
        }

        await eventBus.PublishAsync(
            new UserEmailVerifiedIntegrationEvent(Guid.CreateVersion7(), timeProvider.GetUtcNow(), user.Id),
            cancellationToken
        );

        return Result.Success();
    }
}
