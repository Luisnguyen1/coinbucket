using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Email;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.ForgotPassword;

public sealed record ForgotPasswordCommand(string Email) : ICommand;

internal sealed class ForgotPasswordValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordValidator()
    {
        RuleFor(c => c.Email).NotEmpty().EmailAddress().MaximumLength(256);
    }
}

/// <summary>
/// Starts the password reset flow. Always succeeds with the same generic outcome whether or not an
/// account exists, so the endpoint cannot be used to enumerate registered emails. A reset email with
/// a single-use token (30 minute TTL) is sent when the account exists.
/// </summary>
internal sealed class ForgotPasswordHandler(UserManager<User> userManager, AccountEmailSender emails)
    : ICommandHandler<ForgotPasswordCommand>
{
    public async Task<Result> Handle(ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(command.Email.Trim());
        if (user is not null)
        {
            await emails.SendPasswordResetEmailAsync(user, cancellationToken);
        }

        return Result.Success();
    }
}
