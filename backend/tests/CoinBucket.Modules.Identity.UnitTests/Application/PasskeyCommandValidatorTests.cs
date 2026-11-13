using CoinBucket.Modules.Identity.Application.Auth.Passkeys;
using FluentValidation.TestHelper;

namespace CoinBucket.Modules.Identity.UnitTests.Application;

public class PasskeyCommandValidatorTests
{
    [Fact]
    public void CreatePasskeyOptions_accepts_optional_label_and_rejects_overlong_ones()
    {
        var validator = new CreatePasskeyOptionsValidator();

        var ok = validator.TestValidate(new CreatePasskeyOptionsCommand(Guid.NewGuid(), "Windows Hello"));
        ok.ShouldNotHaveAnyValidationErrors();

        var noLabel = validator.TestValidate(new CreatePasskeyOptionsCommand(Guid.NewGuid()));
        noLabel.ShouldNotHaveAnyValidationErrors();

        var tooLong = validator.TestValidate(new CreatePasskeyOptionsCommand(Guid.NewGuid(), new string('x', 65)));
        tooLong.ShouldHaveValidationErrorFor(c => c.Label);
    }

    [Fact]
    public void VerifyPasskeyRegistration_requires_the_binary_wire_fields()
    {
        var validator = new VerifyPasskeyRegistrationValidator();

        var complete = validator.TestValidate(
            new VerifyPasskeyRegistrationCommand(
                Guid.NewGuid(),
                new PasskeyAttestationResponseDto(
                    "id",
                    "cmF3",
                    "public-key",
                    new PasskeyAttestationResponseDataDto("YXR0", "Y2Q", ["usb"])
                )
            )
        );
        complete.ShouldNotHaveAnyValidationErrors();

        var missing = validator.TestValidate(
            new VerifyPasskeyRegistrationCommand(Guid.NewGuid(), new PasskeyAttestationResponseDto("", "", null, null!))
        );
        missing.ShouldHaveValidationErrorFor("AttestationResponse.RawId");
        missing.ShouldHaveValidationErrorFor("AttestationResponse.Response");
    }

    [Fact]
    public void VerifyPasskeyLogin_requires_ticket_and_assertion_fields()
    {
        var validator = new VerifyPasskeyLoginValidator();

        var ok = validator.TestValidate(
            new VerifyPasskeyLoginCommand(
                "ticket",
                new PasskeyAssertionResponseDto(
                    "id",
                    "cmF3",
                    "public-key",
                    new PasskeyAssertionResponseDataDto("YXV0aERhdGE", "Y2Q", "c2ln", "dXNlcg")
                )
            )
        );
        ok.ShouldNotHaveAnyValidationErrors();

        var missing = validator.TestValidate(
            new VerifyPasskeyLoginCommand("", new PasskeyAssertionResponseDto("", "", null, null!))
        );
        missing.ShouldHaveValidationErrorFor(c => c.Ticket);
        missing.ShouldHaveValidationErrorFor("AssertionResponse.RawId");
    }

    [Fact]
    public void Passwordless_options_reject_malformed_email()
    {
        var validator = new CreatePasskeyPasswordlessOptionsValidator();

        validator.TestValidate(new CreatePasskeyPasswordlessOptionsCommand()).ShouldNotHaveAnyValidationErrors();
        validator
            .TestValidate(new CreatePasskeyPasswordlessOptionsCommand("a@b.co"))
            .ShouldNotHaveAnyValidationErrors();
        validator
            .TestValidate(new CreatePasskeyPasswordlessOptionsCommand("not-an-email"))
            .ShouldHaveValidationErrorFor(c => c.Email);
    }

    [Fact]
    public void DeletePasskey_requires_ids()
    {
        var validator = new DeletePasskeyValidator();

        validator
            .TestValidate(new DeletePasskeyCommand(Guid.NewGuid(), Guid.NewGuid()))
            .ShouldNotHaveAnyValidationErrors();
        var empty = validator.TestValidate(new DeletePasskeyCommand(Guid.Empty, Guid.Empty));
        empty.ShouldHaveValidationErrorFor(c => c.UserId);
        empty.ShouldHaveValidationErrorFor(c => c.PasskeyId);
    }
}
