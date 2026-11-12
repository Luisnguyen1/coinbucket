using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.UnitTests.Domain;

public class UserTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_sets_identity_fields_and_vietnamese_first_defaults()
    {
        var user = User.Create("alice@example.com", "Alice", Now);

        user.Email.ShouldBe("alice@example.com");
        user.UserName.ShouldBe("alice@example.com");
        user.DisplayName.ShouldBe("Alice");
        user.CreatedAt.ShouldBe(Now);
        user.EmailConfirmed.ShouldBeFalse();
        user.PreferredCurrency.ShouldBe(PreferredCurrency.Usd);
        user.Language.ShouldBe(UiLanguage.Vi);
        user.Theme.ShouldBe(UiTheme.System);
        user.TimeZone.ShouldBe("UTC");
    }

    [Fact]
    public void UpdateProfile_replaces_display_name_and_all_preferences()
    {
        var user = User.Create("alice@example.com", "Alice", Now);

        user.UpdateProfile("Alicia", PreferredCurrency.Vnd, UiLanguage.En, UiTheme.Dark, "Asia/Ho_Chi_Minh");

        user.DisplayName.ShouldBe("Alicia");
        user.PreferredCurrency.ShouldBe(PreferredCurrency.Vnd);
        user.Language.ShouldBe(UiLanguage.En);
        user.Theme.ShouldBe(UiTheme.Dark);
        user.TimeZone.ShouldBe("Asia/Ho_Chi_Minh");
    }

    [Fact]
    public void Freeze_sets_a_far_future_lockout_and_Unfreeze_clears_it()
    {
        var user = User.Create("alice@example.com", "Alice", Now);
        var until = Now.AddYears(100);

        user.Freeze(until);
        user.LockoutEnd.ShouldBe(until);

        user.Unfreeze();
        user.LockoutEnd.ShouldBeNull();
    }
}
