using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Users;

public sealed record UpdateProfileCommand(
    Guid UserId,
    string DisplayName,
    string PreferredCurrency,
    string Language,
    string Theme,
    string TimeZone
) : ICommand<UserProfileDto>;

internal sealed class UpdateProfileValidator : AbstractValidator<UpdateProfileCommand>
{
    private static readonly string[] Currencies = ["usd", "vnd", "eur"];
    private static readonly string[] Languages = ["vi", "en"];
    private static readonly string[] Themes = ["system", "light", "dark"];

    public UpdateProfileValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.DisplayName).NotEmpty().MaximumLength(User.DisplayNameMaxLength);

        RuleFor(c => c.PreferredCurrency)
            .NotEmpty()
            .Must(c => Currencies.Contains(c.ToLowerInvariant()))
            .WithMessage("Preferred currency must be one of: usd, vnd, eur.");

        RuleFor(c => c.Language)
            .NotEmpty()
            .Must(l => Languages.Contains(l.ToLowerInvariant()))
            .WithMessage("Language must be one of: vi, en.");

        RuleFor(c => c.Theme)
            .NotEmpty()
            .Must(t => Themes.Contains(t.ToLowerInvariant()))
            .WithMessage("Theme must be one of: system, light, dark.");

        RuleFor(c => c.TimeZone)
            .NotEmpty()
            .MaximumLength(PreferencesRules.TimeZoneMaxLength)
            .Must(PreferencesRules.IsValidTimeZone)
            .WithMessage("Time zone must be a valid IANA identifier, e.g. Asia/Ho_Chi_Minh.");
    }
}

internal sealed class UpdateProfileHandler(UserManager<User> userManager)
    : ICommandHandler<UpdateProfileCommand, UserProfileDto>
{
    public async Task<Result<UserProfileDto>> Handle(UpdateProfileCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        user.UpdateProfile(
            command.DisplayName.Trim(),
            ParseEnum<PreferredCurrency>(command.PreferredCurrency),
            ParseEnum<UiLanguage>(command.Language),
            ParseEnum<UiTheme>(command.Theme),
            command.TimeZone.Trim()
        );

        var updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return IdentityErrors.ProfileUpdateFailed;
        }

        return UserProfileDto.From(user);
    }

    // Validators guarantee the inputs parse; default keeps the compiler happy for garbage bypassing them.
    private static TEnum ParseEnum<TEnum>(string value)
        where TEnum : struct, Enum => Enum.TryParse<TEnum>(value, ignoreCase: true, out var parsed) ? parsed : default;
}
