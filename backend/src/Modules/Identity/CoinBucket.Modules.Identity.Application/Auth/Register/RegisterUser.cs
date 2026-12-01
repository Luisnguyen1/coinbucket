using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Email;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.Register;

public sealed record RegisterUserCommand(string Email, string Password, string DisplayName)
    : ICommand<RegisterResponse>;

/// <summary>Deliberately identical whether the email was free or already registered.</summary>
public sealed record RegisterResponse(string Message)
{
    public static readonly RegisterResponse CheckInbox = new("Check your inbox to continue.");
}

internal sealed class RegisterUserValidator : AbstractValidator<RegisterUserCommand>
{
    public RegisterUserValidator()
    {
        RuleFor(c => c.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(c => c.Password).NotEmpty().MinimumLength(12).MaximumLength(128);
        RuleFor(c => c.DisplayName).NotEmpty().MaximumLength(64);
    }
}

internal sealed class RegisterUserHandler(
    UserManager<User> userManager,
    AccountEmailSender emails,
    IBreachedPasswordChecker breachedPasswords,
    IEventBus eventBus,
    TimeProvider timeProvider
) : ICommandHandler<RegisterUserCommand, RegisterResponse>
{
    public async Task<Result<RegisterResponse>> Handle(RegisterUserCommand command, CancellationToken cancellationToken)
    {
        var email = command.Email.Trim();

        // Never reveal whether an email is registered: notify the owner and return the same response.
        if (await userManager.FindByEmailAsync(email) is { } existing)
        {
            await emails.SendAccountExistsEmailAsync(existing, cancellationToken);
            return RegisterResponse.CheckInbox;
        }

        // k-anonymity HIBP check (SEC-006). Fails open on network errors so offline dev works.
        if (await breachedPasswords.IsBreachedAsync(command.Password, cancellationToken))
        {
            return IdentityErrors.PasswordBreached;
        }

        var now = timeProvider.GetUtcNow();
        var user = User.Create(email, command.DisplayName.Trim(), now);
        var created = await userManager.CreateAsync(user, command.Password);

        if (!created.Succeeded)
        {
            return ToValidationError(created);
        }

        // Best-effort: the user can resend from the app if SMTP is unavailable.
        await emails.SendVerificationEmailAsync(user, cancellationToken);

        await eventBus.PublishAsync(
            new UserRegisteredIntegrationEvent(Guid.CreateVersion7(), now, user.Id, email),
            cancellationToken
        );

        return RegisterResponse.CheckInbox;
    }

    private static ValidationError ToValidationError(IdentityResult result) =>
        new(
            result
                .Errors.GroupBy(e => e.Code.StartsWith("Password", StringComparison.Ordinal) ? "password" : "email")
                .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray())
        );
}
