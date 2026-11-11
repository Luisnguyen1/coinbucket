using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.AntiPhishing;

/// <summary>
/// Sets or replaces the anti-phishing code (SEC-004). Requires the password. The code is rendered
/// prominently in every Identity email so users can spot spoofed mail.
/// </summary>
public sealed record SetAntiPhishingCodeCommand(Guid UserId, string Password, string Code) : ICommand;

internal sealed class SetAntiPhishingCodeValidator : AbstractValidator<SetAntiPhishingCodeCommand>
{
    public SetAntiPhishingCodeValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Password).NotEmpty();
        RuleFor(c => c.Code)
            .NotEmpty()
            .MinimumLength(User.AntiPhishingCodeMinLength)
            .MaximumLength(User.AntiPhishingCodeMaxLength)
            .Must(c => c.Trim().Length >= User.AntiPhishingCodeMinLength)
            .WithMessage(
                $"The anti-phishing code must be {User.AntiPhishingCodeMinLength}-{User.AntiPhishingCodeMaxLength} characters."
            );
    }
}

internal sealed class SetAntiPhishingCodeHandler(UserManager<User> userManager)
    : ICommandHandler<SetAntiPhishingCodeCommand>
{
    public async Task<Result> Handle(SetAntiPhishingCodeCommand command, CancellationToken cancellationToken)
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

        user.SetAntiPhishingCode(command.Code);
        var updated = await userManager.UpdateAsync(user);
        return updated.Succeeded ? Result.Success() : IdentityErrors.ProfileUpdateFailed;
    }
}
