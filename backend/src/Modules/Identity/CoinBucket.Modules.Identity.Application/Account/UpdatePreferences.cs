using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Account;

public sealed record UpdatePreferencesCommand(Guid UserId, string Currency, string Theme, string TimeZone)
    : ICommand<UserPreferencesDto>;

internal sealed class UpdatePreferencesValidator : AbstractValidator<UpdatePreferencesCommand>
{
    public UpdatePreferencesValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Currency)
            .Cascade(CascadeMode.Stop)
            .Must(currency => UserPreferences.IsSupportedCurrency(UserPreferences.NormalizeCurrency(currency)))
            .WithMessage($"Currency must be one of {string.Join(", ", UserPreferences.SupportedCurrencies)}.");
        RuleFor(c => c.Theme)
            .Cascade(CascadeMode.Stop)
            .Must(theme => UserPreferences.TryParseTheme(theme, out _))
            .WithMessage("Theme must be one of system, light, dark.");
        RuleFor(c => c.TimeZone)
            .Cascade(CascadeMode.Stop)
            .Must(UserPreferences.IsKnownTimeZone)
            .WithMessage("Time zone must be a valid IANA time zone, for example Asia/Ho_Chi_Minh.");
    }
}

internal sealed class UpdatePreferencesHandler(UserManager<User> userManager, TimeProvider timeProvider)
    : ICommandHandler<UpdatePreferencesCommand, UserPreferencesDto>
{
    public async Task<Result<UserPreferencesDto>> Handle(
        UpdatePreferencesCommand command,
        CancellationToken cancellationToken
    )
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        UserPreferences.TryParseTheme(command.Theme, out var theme);
        var preferences = UserPreferences.Create(command.Currency, theme, command.TimeZone);

        user.UpdatePreferences(preferences, timeProvider.GetUtcNow());
        var updated = await userManager.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            return IdentityErrors.ProfileUpdateFailed;
        }

        return UserPreferencesDto.From(user.Preferences);
    }
}
