using CoinBucket.Modules.Identity.Application.Email;

namespace CoinBucket.Modules.Identity.UnitTests.Application;

public class EmailTemplatesTests
{
    private const string Link = "http://localhost:5173/verify-email?userId=abc&token=xyz";

    [Fact]
    public void Subjects_are_prefixed_with_the_brand()
    {
        EmailTemplates.VerificationEmail("Alice", Link, null).Subject.ShouldStartWith("[CoinBucket] ");
        EmailTemplates.PasswordResetEmail("Alice", Link, null).Subject.ShouldStartWith("[CoinBucket] ");
    }

    [Fact]
    public void Verification_email_is_bilingual_vietnamese_first_and_contains_the_link()
    {
        var email = EmailTemplates.VerificationEmail("Alice", Link, null);

        email.TextBody.ShouldContain("Xin chào Alice");
        email.TextBody.ShouldContain(Link);

        // VI block comes before the EN block in both bodies.
        var viAt = email.TextBody.IndexOf("Xin chào", StringComparison.Ordinal);
        var enAt = email.TextBody.IndexOf("Hello", StringComparison.Ordinal);
        viAt.ShouldBeGreaterThanOrEqualTo(0);
        enAt.ShouldBeGreaterThan(viAt);

        email.HtmlBody.ShouldContain("Xin chào");
        email.HtmlBody.ShouldContain($"href=\"{Link}\"");
    }

    [Fact]
    public void Password_reset_email_is_bilingual_and_contains_the_link()
    {
        var email = EmailTemplates.PasswordResetEmail("Alice", Link, null);

        email.TextBody.ShouldContain("Đặt lại mật khẩu");
        email.TextBody.ShouldContain("reset the password");
        email.TextBody.ShouldContain(Link);
        email.HtmlBody.ShouldContain(Link);
    }

    [Fact]
    public void Html_body_escapes_the_display_name()
    {
        var email = EmailTemplates.VerificationEmail("<script>&", Link, null);

        email.HtmlBody.ShouldNotContain("<script>");
        email.HtmlBody.ShouldContain("&lt;script&gt;&amp;");
        // The plain-text body is harmless by nature and keeps the raw name.
        email.TextBody.ShouldContain("<script>&");
    }
}
