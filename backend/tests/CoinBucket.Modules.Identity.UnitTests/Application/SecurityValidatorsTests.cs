using CoinBucket.Modules.Identity.Application.Auth.AntiPhishing;
using CoinBucket.Modules.Identity.Application.ApiKeys;
using CoinBucket.Modules.Identity.Application.Auth.LoginTwoFactor;
using CoinBucket.Modules.Identity.Application.Auth.TwoFactor;

namespace CoinBucket.Modules.Identity.UnitTests.Application;

public class SecurityValidatorsTests
{
    [Fact]
    public void Anti_phishing_code_requires_password_and_4_to_20_characters()
    {
        var validator = new SetAntiPhishingCodeValidator();

        validator.Validate(new SetAntiPhishingCodeCommand(Guid.NewGuid(), "coffee123", "pw")).IsValid.ShouldBeTrue();
        validator.Validate(new SetAntiPhishingCodeCommand(Guid.NewGuid(), "abc", "pw")).IsValid.ShouldBeFalse();
        validator
            .Validate(new SetAntiPhishingCodeCommand(Guid.NewGuid(), "this-code-is-way-too-long", "pw"))
            .IsValid.ShouldBeFalse();
        validator.Validate(new SetAntiPhishingCodeCommand(Guid.NewGuid(), "coffee123", "")).IsValid.ShouldBeFalse();
        validator.Validate(new SetAntiPhishingCodeCommand(Guid.NewGuid(), "  ab ", "pw")).IsValid.ShouldBeFalse(); // trims below minimum
    }

    [Fact]
    public void Api_key_requires_label_scope_and_two_factor_code()
    {
        var validator = new CreateApiKeyValidator();

        validator.Validate(new CreateApiKeyCommand(Guid.NewGuid(), "Bot", ["read"], [], "123456")).IsValid.ShouldBeTrue();
        validator.Validate(new CreateApiKeyCommand(Guid.NewGuid(), "", ["read"], [], "123456")).IsValid.ShouldBeFalse();
        validator.Validate(new CreateApiKeyCommand(Guid.NewGuid(), "Bot", [], [], "123456")).IsValid.ShouldBeFalse();
        validator.Validate(new CreateApiKeyCommand(Guid.NewGuid(), "Bot", ["read"], [], "")).IsValid.ShouldBeFalse();
        validator
            .Validate(new CreateApiKeyCommand(Guid.NewGuid(), "Bot", ["read", "admin"], [], "123456"))
            .IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Ip_whitelist_accepts_ip_and_cidr_and_rejects_invalid()
    {
        var validator = new CreateApiKeyValidator();

        validator
            .Validate(new CreateApiKeyCommand(Guid.NewGuid(), "Bot", ["read"], ["203.0.113.5", "2001:db8::/32"], "123456"))
            .IsValid.ShouldBeTrue();
        validator
            .Validate(new CreateApiKeyCommand(Guid.NewGuid(), "Bot", ["read"], ["example.com"], "123456"))
            .IsValid.ShouldBeFalse();
        validator
            .Validate(
                new CreateApiKeyCommand(
                    Guid.NewGuid(),
                    "Bot",
                    ["read"],
                    Enumerable.Range(0, 21).Select(i => $"203.0.113.{i}").ToList(),
                    "123456"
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
