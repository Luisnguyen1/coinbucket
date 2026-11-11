using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Email;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.ResendVerification;

public sealed record ResendVerificationCommand(string Email) : ICommand;

internal sealed class ResendVerificationValidator : AbstractValidator<ResendVerificationCommand>
{
    public ResendVerificationValidator()
    {
        RuleFor(c => c.Email).NotEmpty().EmailAddress().MaximumLength(256);
    }
}

/// <summary>
/// Re-sends the verification email. Always succeeds with the same generic outcome whether or not an
/// account exists, so the endpoint cannot be used to enumerate registered emails. Rate-limited at
/// the endpoint (per IP) to prevent mail bombing.
/// </summary>
internal sealed class ResendVerificationHandler(UserManager<User> userManager, AccountEmailSender emails)
    : ICommandHandler<ResendVerificationCommand>
{
    public async Task<Result> Handle(ResendVerificationCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(command.Email.Trim());
        if (user is not null && !user.EmailConfirmed)
        {
            await emails.SendVerificationEmailAsync(user, cancellationToken);
        }

        return Result.Success();
    }
}
