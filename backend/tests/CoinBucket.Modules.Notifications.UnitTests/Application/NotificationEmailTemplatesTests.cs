using CoinBucket.Modules.Notifications.Application.Emails;

namespace CoinBucket.Modules.Notifications.UnitTests.Application;

public class NotificationEmailTemplatesTests
{
    [Theory]
    [InlineData(null, "vi")]
    [InlineData("", "vi")]
    [InlineData("fr", "vi")]
    [InlineData("VI", "vi")]
    [InlineData("en", "en")]
    public void NormalizeLocale_unsupported_or_missing_falls_back_to_vietnamese(string? locale, string expected)
    {
        NotificationEmailTemplates.NormalizeLocale(locale).ShouldBe(expected);
    }

    [Fact]
    public void Welcome_vietnamese_is_vietnamese_first_by_default()
    {
        var email = NotificationEmailTemplates.Welcome("vi", "An", null);

        email.Subject.ShouldStartWith("[CoinBucket] Chào mừng");
        email.TextBody.ShouldContain("Chào mừng bạn đến với CoinBucket");
        email.TextBody.ShouldNotContain("Welcome to CoinBucket");
        email.HtmlBody.ShouldContain("<html lang=\"vi\">");
        email.HtmlBody.ShouldContain("<strong>An</strong>");
    }

    [Fact]
    public void Welcome_english_renders_the_english_variant()
    {
        var email = NotificationEmailTemplates.Welcome("en", "Ann", null);

        email.Subject.ShouldStartWith("[CoinBucket] Welcome");
        email.TextBody.ShouldContain("Your account is ready");
        email.TextBody.ShouldNotContain("Chào mừng");
        email.HtmlBody.ShouldContain("<html lang=\"en\">");
    }

    [Fact]
    public void Welcome_links_to_the_configured_site_and_omits_the_link_when_unknown()
    {
        var withUrl = NotificationEmailTemplates.Welcome("vi", "An", null, "https://coinbucket.example.com");
        withUrl.HtmlBody.ShouldContain("href=\"https://coinbucket.example.com/\"");
        withUrl.HtmlBody.ShouldNotContain("coinbucket.vn");

        var withoutUrl = NotificationEmailTemplates.Welcome("en", "Ann", null);
        withoutUrl.HtmlBody.ShouldNotContain("<a href");
        NotificationEmailTemplates
            .Welcome("en", "Ann", null, "javascript:alert(1)")
            .HtmlBody.ShouldNotContain("<a href");
    }

    [Fact]
    public void Welcome_without_a_display_name_uses_a_generic_greeting()
    {
        var email = NotificationEmailTemplates.Welcome("vi", null, null);

        email.HtmlBody.ShouldNotContain("<strong>");
        email.HtmlBody.ShouldContain("Xin chào!");
    }

    [Fact]
    public void Security_alert_contains_title_and_body_in_both_bodies()
    {
        var email = NotificationEmailTemplates.SecurityAlert(
            "en",
            "Ann",
            "New device login",
            "Chrome on Windows from Hanoi",
            null
        );

        email.Subject.ShouldContain("Security alert: New device login");
        email.TextBody.ShouldContain("New device login");
        email.TextBody.ShouldContain("Chrome on Windows from Hanoi");
        email.HtmlBody.ShouldContain("<strong>New device login</strong>");
    }

    [Fact]
    public void Anti_phishing_code_renders_the_footer_in_both_bodies()
    {
        var email = NotificationEmailTemplates.SecurityAlert(
            "vi",
            "An",
            "Đăng nhập mới",
            "Thiết bị mới",
            "AN-PHISH-42"
        );

        email.TextBody.ShouldContain("AN-PHISH-42");
        email.HtmlBody.ShouldContain("AN-PHISH-42");
        email.HtmlBody.ShouldContain("mã chống lừa đảo");
    }

    [Fact]
    public void Templates_without_anti_phishing_code_omit_the_footer()
    {
        var email = NotificationEmailTemplates.KycStatusChanged("vi", "An", "Đã xác minh", null, null);

        email.TextBody.ShouldNotContain("mã chống lừa đảo");
        email.HtmlBody.ShouldNotContain("anti-phishing code");
    }

    [Fact]
    public void Html_output_escapes_user_supplied_values()
    {
        var email = NotificationEmailTemplates.SecurityAlert(
            "vi",
            "<script>x</script>",
            "Title <b>",
            "Body & \"quotes\"",
            null
        );

        email.HtmlBody.ShouldNotContain("<script>x</script>");
        email.HtmlBody.ShouldContain("&lt;script&gt;");
        email.HtmlBody.ShouldContain("Title &lt;b&gt;");
        email.HtmlBody.ShouldContain("&amp; &quot;quotes&quot;");
    }

    [Fact]
    public void Kyc_status_changed_shows_the_new_status()
    {
        var email = NotificationEmailTemplates.KycStatusChanged(
            "vi",
            "An",
            "Đang chờ duyệt",
            "Vui lòng gửi lại ảnh CCCD",
            null
        );

        email.Subject.ShouldContain("Đang chờ duyệt");
        email.TextBody.ShouldContain("Trạng thái mới: Đang chờ duyệt");
        email.TextBody.ShouldContain("Vui lòng gửi lại ảnh CCCD");
    }

    [Fact]
    public void Price_alert_placeholder_renders_headline_and_body()
    {
        var email = NotificationEmailTemplates.PriceAlert(
            "en",
            "Ann",
            "BTC crossed $100,000",
            "You asked to be notified above 100k.",
            null
        );

        email.Subject.ShouldContain("Price alert: BTC crossed $100,000");
        email.TextBody.ShouldContain("You asked to be notified above 100k.");
    }
}
