using CoinBucket.Modules.Identity.Application.Auth.ForgotPassword;
using CoinBucket.Modules.Identity.Application.Auth.ResendVerification;
using CoinBucket.Modules.Identity.Application.Auth.ResetPassword;
using CoinBucket.Modules.Identity.Application.Auth.VerifyEmail;

namespace CoinBucket.Modules.Identity.UnitTests.Application;

public class AuthCommandValidatorTests
{
    [Theory]
    [InlineData("alice@example.com", true)]
    [InlineData("", false)]
    [InlineData("not-an-email", false)]
    public void Forgot_password_email_is_validated(string email, bool expected)
    {
        var result = new ForgotPasswordValidator().Validate(new ForgotPasswordCommand(email));
        result.IsValid.ShouldBe(expected);
    }

    [Theory]
    [InlineData("alice@example.com", true)]
    [InlineData("", false)]
    [InlineData("not-an-email", false)]
    public void Resend_verification_email_is_validated(string email, bool expected)
    {
        var result = new ResendVerificationValidator().Validate(new ResendVerificationCommand(email));
        result.IsValid.ShouldBe(expected);
    }

    [Fact]
    public void Verify_email_requires_user_and_token()
    {
        var validator = new VerifyEmailValidator();
        validator.Validate(new VerifyEmailCommand(Guid.NewGuid(), "token")).IsValid.ShouldBeTrue();
        validator.Validate(new VerifyEmailCommand(Guid.Empty, "token")).IsValid.ShouldBeFalse();
        validator.Validate(new VerifyEmailCommand(Guid.NewGuid(), "")).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Reset_password_requires_all_fields_and_a_minimal_password()
    {
        var validator = new ResetPasswordValidator();
        validator.Validate(new ResetPasswordCommand(Guid.NewGuid(), "token", "Sup3rSecret!")).IsValid.ShouldBeTrue();
        validator.Validate(new ResetPasswordCommand(Guid.NewGuid(), "", "Sup3rSecret!")).IsValid.ShouldBeFalse();
        validator.Validate(new ResetPasswordCommand(Guid.NewGuid(), "token", "short")).IsValid.ShouldBeFalse();
    }
}
