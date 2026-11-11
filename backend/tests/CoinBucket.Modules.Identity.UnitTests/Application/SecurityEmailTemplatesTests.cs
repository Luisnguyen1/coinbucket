using CoinBucket.Modules.Identity.Application.Email;

namespace CoinBucket.Modules.Identity.UnitTests.Application;

public class SecurityEmailTemplatesTests
{
    [Fact]
    public void Anti_phishing_code_is_prominent_in_every_template_when_set()
    {
        var verification = EmailTemplates.VerificationEmail("Alice", "https://cb.local/verify", "coffee123");
        var reset = EmailTemplates.PasswordResetEmail("Alice", "https://cb.local/reset", "coffee123");
        var newDevice = EmailTemplates.NewDeviceLoginEmail(
            "Alice",
            "Windows PC",
            "Chrome",
            "Windows",
            "203.0.113.5",
            DateTimeOffset.UtcNow,
            "https://cb.local/forgot-password",
            "https://cb.local/security/sessions",
            "coffee123"
        );

        foreach (var email in new[] { verification, reset, newDevice })
        {
            email.TextBody.ShouldContain("Mã chống lừa đảo / Anti-phishing code: coffee123");
            email.HtmlBody.ShouldContain("Anti-phishing code: coffee123");
        }

        // The banner is at the top, before the greeting.
        verification
            .HtmlBody.IndexOf("Anti-phishing code", StringComparison.Ordinal)
            .ShouldBeLessThan(verification.HtmlBody.IndexOf("Alice", StringComparison.Ordinal));
    }

    [Fact]
    public void Templates_have_no_banner_without_a_code()
    {
        var verification = EmailTemplates.VerificationEmail("Alice", "https://cb.local/verify", null);

        verification.TextBody.ShouldNotContain("Anti-phishing");
        verification.HtmlBody.ShouldNotContain("Anti-phishing");
    }

    [Fact]
    public void New_device_email_lists_the_device_and_both_action_links()
    {
        var email = EmailTemplates.NewDeviceLoginEmail(
            "Alice",
            "iPhone",
            "Safari",
            "iOS",
            "198.51.100.7",
            new DateTimeOffset(2026, 11, 11, 10, 30, 0, TimeSpan.Zero),
            "https://cb.local/forgot-password",
            "https://cb.local/security/sessions",
            null
        );

        email.Subject.ShouldContain("New device sign-in");
        email.TextBody.ShouldContain("iPhone");
        email.TextBody.ShouldContain("198.51.100.7");
        email.TextBody.ShouldContain("https://cb.local/forgot-password");
        email.TextBody.ShouldContain("https://cb.local/security/sessions");
        email.HtmlBody.ShouldContain("https://cb.local/security/sessions");
    }
}
