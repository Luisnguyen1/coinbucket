using System.Buffers.Text;
using System.Text;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.PasswordReset;

public sealed record ForgotPasswordCommand(string Email) : ICommand;

internal sealed class ForgotPasswordValidator : AbstractValidator<ForgotPasswordCommand>
{
    public ForgotPasswordValidator() => RuleFor(c => c.Email).NotEmpty().EmailAddress().MaximumLength(256);
}

internal sealed class ForgotPasswordHandler(
    UserManager<User> userManager,
    IAuthThrottle throttle,
    IIdentityEmails emails,
    IIdentityLinkBuilder links
) : ICommandHandler<ForgotPasswordCommand>
{
    public async Task<Result> Handle(ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        var email = command.Email.Trim();

        // Always succeed, whether or not the email exists or the throttle blocks the send.
        if (!(await throttle.HitAsync("forgot", email, cancellationToken)).IsAllowed)
        {
            return Result.Success();
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return Result.Success();
        }

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var encodedToken = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token));
        await emails.SendPasswordResetAsync(user, links.PasswordReset(user.Id, encodedToken), cancellationToken);

        return Result.Success();
    }
}
