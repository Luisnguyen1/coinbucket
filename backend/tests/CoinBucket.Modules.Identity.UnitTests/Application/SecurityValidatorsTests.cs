using CoinBucket.Modules.Identity.Application.Auth.AntiPhishing;
using CoinBucket.Modules.Identity.Application.Auth.ApiKeys;
using CoinBucket.Modules.Identity.Application.Auth.LoginTwoFactor;
using CoinBucket.Modules.Identity.Application.Auth.TwoFactor;

namespace CoinBucket.Modules.Identity.UnitTests.Application;

public class SecurityValidatorsTests
{
    [Fact]
    public void Anti_phishing_code_requires_password_and_4_to_20_characters()
    {
        var validator = new SetAntiPhishingCodeValidator();

        validator.Validate(new SetAntiPhishingCodeCommand(Guid.NewGuid(), "pw", "coffee123")).IsValid.ShouldBeTrue();
        validator.Validate(new SetAntiPhishingCodeCommand(Guid.NewGuid(), "pw", "abc")).IsValid.ShouldBeFalse();
        validator
            .Validate(new SetAntiPhishingCodeCommand(Guid.NewGuid(), "pw", "this-code-is-way-too-long"))
            .IsValid.ShouldBeFalse();
        validator.Validate(new SetAntiPhishingCodeCommand(Guid.NewGuid(), "", "coffee123")).IsValid.ShouldBeFalse();
        validator.Validate(new SetAntiPhishingCodeCommand(Guid.NewGuid(), "pw", "  ab ")).IsValid.ShouldBeFalse(); // trims below minimum
    }

    [Fact]
    public void Api_key_requires_label_and_at_least_one_known_scope()
    {
        var validator = new CreateApiKeyValidator();

        validator.Validate(new CreateApiKeyCommand(Guid.NewGuid(), "Bot", ["read"], [], false)).IsValid.ShouldBeTrue();
        validator.Validate(new CreateApiKeyCommand(Guid.NewGuid(), "", ["read"], [], false)).IsValid.ShouldBeFalse();
        validator.Validate(new CreateApiKeyCommand(Guid.NewGuid(), "Bot", [], [], false)).IsValid.ShouldBeFalse();
        validator
            .Validate(new CreateApiKeyCommand(Guid.NewGuid(), "Bot", ["read", "admin"], [], false))
            .IsValid.ShouldBeFalse();
        validator
            .Validate(new CreateApiKeyCommand(Guid.NewGuid(), "Bot", ["read", "READ"], [], false))
            .IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Withdraw_scope_requires_a_non_empty_ip_whitelist()
    {
        var validator = new CreateApiKeyValidator();

        var withoutWhitelist = validator.Validate(
            new CreateApiKeyCommand(Guid.NewGuid(), "Bot", ["read", "withdraw"], [], false)
        );
        withoutWhitelist.IsValid.ShouldBeFalse();
        withoutWhitelist.Errors.ShouldContain(e => e.PropertyName == "IpWhitelist");

        validator
            .Validate(new CreateApiKeyCommand(Guid.NewGuid(), "Bot", ["read", "withdraw"], ["203.0.113.5"], false))
            .IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Ip_whitelist_entries_must_be_valid_addresses()
    {
        var validator = new CreateApiKeyValidator();

        validator
            .Validate(new CreateApiKeyCommand(Guid.NewGuid(), "Bot", ["read"], ["203.0.113.5", "2001:db8::1"], false))
            .IsValid.ShouldBeTrue();
        validator
            .Validate(new CreateApiKeyCommand(Guid.NewGuid(), "Bot", ["read"], ["example.com"], false))
            .IsValid.ShouldBeFalse();
        validator
            .Validate(
                new CreateApiKeyCommand(
                    Guid.NewGuid(),
                    "Bot",
                    ["read"],
                    Enumerable.Range(0, 21).Select(i => $"203.0.113.{i}").ToList(),
                    false
                )
            )
            .IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Two_factor_commands_require_all_fields()
    {
        var userId = Guid.NewGuid();

        new SetupTwoFactorValidator().Validate(new SetupTwoFactorCommand(userId, "pw")).IsValid.ShouldBeTrue();
        new SetupTwoFactorValidator().Validate(new SetupTwoFactorCommand(userId, "")).IsValid.ShouldBeFalse();

        new EnableTwoFactorValidator()
            .Validate(new EnableTwoFactorCommand(userId, "pw", "123456"))
            .IsValid.ShouldBeTrue();
        new EnableTwoFactorValidator().Validate(new EnableTwoFactorCommand(userId, "pw", "")).IsValid.ShouldBeFalse();

        new DisableTwoFactorValidator()
            .Validate(new DisableTwoFactorCommand(userId, "pw", "123456"))
            .IsValid.ShouldBeTrue();
        new DisableTwoFactorValidator()
            .Validate(new DisableTwoFactorCommand(Guid.Empty, "pw", "123456"))
            .IsValid.ShouldBeFalse();

        var loginValidator = new CompleteTwoFactorLoginValidator();
        loginValidator.Validate(new CompleteTwoFactorLoginCommand("challenge", Code: "123456")).IsValid.ShouldBeTrue();
        loginValidator
            .Validate(new CompleteTwoFactorLoginCommand("challenge", RecoveryCode: "ABCD-EFGH-IJKL"))
            .IsValid.ShouldBeTrue();
        loginValidator.Validate(new CompleteTwoFactorLoginCommand("", Code: "123456")).IsValid.ShouldBeFalse();
        loginValidator.Validate(new CompleteTwoFactorLoginCommand("challenge")).IsValid.ShouldBeFalse();
        loginValidator
            .Validate(new CompleteTwoFactorLoginCommand("challenge", Code: "123456", RecoveryCode: "ABCD-EFGH-IJKL"))
            .IsValid.ShouldBeFalse();
    }
}
