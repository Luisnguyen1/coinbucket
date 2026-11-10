using System.Buffers.Text;
using System.Text;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.Register;

public sealed record RegisterUserCommand(string Email, string Password, string DisplayName) : ICommand<UserDto>;

internal sealed class RegisterUserValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserValidator()
    {
        RuleFor(c => c.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(c => c.Password).NotEmpty().MinimumLength(8).MaximumLength(128);
        RuleFor(c => c.DisplayName).NotEmpty().MaximumLength(64);
    }
}

internal sealed class RegisterUserHandler(
    UserManager<User> userManager,
    IEventBus eventBus,
    IIdentityEmails emails,
    IIdentityLinkBuilder links,
    TimeProvider timeProvider
) : ICommandHandler<RegisterUserCommand, UserDto>
{
    public async Task<Result<UserDto>> Handle(RegisterUserCommand command, CancellationToken cancellationToken)
    {
        var email = command.Email.Trim();

        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return IdentityErrors.EmailTaken;
        }

        var now = timeProvider.GetUtcNow();
        var user = User.Create(email, command.DisplayName.Trim(), now);
        var created = await userManager.CreateAsync(user, command.Password);

        if (!created.Succeeded)
        {
            return ToValidationError(created);
        }

        await eventBus.PublishAsync(
            new UserRegisteredIntegrationEvent(Guid.CreateVersion7(), now, user.Id, email),
            cancellationToken
        );

        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedToken = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(token));
        await emails.SendEmailVerificationAsync(
            user,
            links.EmailVerification(user.Id, encodedToken),
            cancellationToken
        );

        return UserDto.From(user);
    }

    private static ValidationError ToValidationError(IdentityResult result) =>
        new(
            result
                .Errors.GroupBy(e => e.Code.StartsWith("Password", StringComparison.Ordinal) ? "password" : "email")
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray())
        );
}
