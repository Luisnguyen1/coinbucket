using System.Buffers.Text;
using System.Text;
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
        RuleFor(c => c.Token).NotEmpty().MaximumLength(2048);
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
            return IdentityErrors.InvalidVerificationToken;
        }

        // Confirming twice is harmless: email clients often prefetch links.
        if (user.EmailConfirmed)
        {
            return Result.Success();
        }

        string token;
        try
        {
            token = Encoding.UTF8.GetString(Base64Url.DecodeFromChars(command.Token));
        }
        catch (FormatException)
        {
            return IdentityErrors.InvalidVerificationToken;
        }

        var confirmed = await userManager.ConfirmEmailAsync(user, token);
        if (!confirmed.Succeeded)
        {
            return IdentityErrors.InvalidVerificationToken;
        }

        await eventBus.PublishAsync(
            new UserEmailVerifiedIntegrationEvent(Guid.CreateVersion7(), timeProvider.GetUtcNow(), user.Id),
            cancellationToken
        );

        return Result.Success();
    }
}
