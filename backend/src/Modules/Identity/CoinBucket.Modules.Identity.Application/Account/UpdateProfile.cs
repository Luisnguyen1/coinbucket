using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Account;

public sealed record UpdateProfileCommand(Guid UserId, string DisplayName) : ICommand<ProfileDto>;

internal sealed class UpdateProfileValidator : AbstractValidator<UpdateProfileCommand>
{
    public UpdateProfileValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.DisplayName)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .WithMessage("Display name is required.")
            .Must(name => name.Trim().Length is >= 1 and <= 64)
            .WithMessage("Display name must be between 1 and 64 characters.")
            .Must(name => !name.Any(char.IsControl))
            .WithMessage("Display name must not contain control characters.");
    }
}

internal sealed class UpdateProfileHandler(UserManager<User> userManager, TimeProvider timeProvider)
    : ICommandHandler<UpdateProfileCommand, ProfileDto>
{
    public async Task<Result<ProfileDto>> Handle(UpdateProfileCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        user.UpdateProfile(command.DisplayName.Trim(), timeProvider.GetUtcNow());
        var updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return IdentityErrors.ProfileUpdateFailed;
        }

        return ProfileDto.From(user);
    }
}
