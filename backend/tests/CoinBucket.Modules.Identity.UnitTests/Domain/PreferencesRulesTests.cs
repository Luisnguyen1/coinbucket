using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.UnitTests.Domain;

public class PreferencesRulesTests
{
    [Theory]
    [InlineData("UTC")]
    [InlineData("Asia/Ho_Chi_Minh")]
    [InlineData("America/New_York")]
    [InlineData("Etc/GMT+7")]
    [InlineData("Australia/Lord_Howe")]
    public void Valid_iana_ids_are_accepted(string timeZone) =>
        PreferencesRules.IsValidTimeZone(timeZone).ShouldBeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a zone")]
    [InlineData("Asia//Ho_Chi_Minh")] // empty segment
    [InlineData("a/b/c/d")] // at most three segments
    [InlineData("/Asia/Ho_Chi_Minh")]
    [InlineData("Asia/")]
    public void Invalid_iana_ids_are_rejected(string timeZone) =>
        PreferencesRules.IsValidTimeZone(timeZone).ShouldBeFalse();

    [Fact]
    public void Ids_longer_than_64_characters_are_rejected() =>
        PreferencesRules.IsValidTimeZone(new string('a', 65)).ShouldBeFalse();
}
