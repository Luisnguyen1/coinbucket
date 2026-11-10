using System.Buffers.Text;
using System.Text;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.VerifyEmail;

public sealed record ResendVerificationEmailCommand(Guid UserId) : ICommand;

internal sealed class ResendVerificationEmailValidator : AbstractValidator<ResendVerificationEmailCommand>
{
    public ResendVerificationEmailValidator() => RuleFor(c => c.UserId).NotEmpty();
}

internal sealed class ResendVerificationEmailHandler(
    UserManager<User> userManager,
    IVerificationEmailLimiter limiter,
    IIdentityEmails emails,
    IIdentityLinkBuilder links,
    TimeProvider timeProvider
) : ICommandHandler<ResendVerificationEmailCommand>
{
    public async Task<Result> Handle(ResendVerificationEmailCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (user.EmailConfirmed)
        {
            return IdentityErrors.EmailAlreadyVerified;
        }

        if (!await limiter.TryAcquireAsync(user.Id, timeProvider.GetUtcNow(), cancellationToken))
        {
            return IdentityErrors.TooManyRequests;
        }

        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedToken = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token));
        await emails.SendEmailVerificationAsync(
            user,
            links.EmailVerification(user.Id, encodedToken),
            cancellationToken
        );

        return Result.Success();
    }
}
