using System.Text;
using CoinBucket.Modules.Notifications.Application.Abstractions;

namespace CoinBucket.Modules.Notifications.Application.Emails;

/// <summary>
/// Versioned notification email templates (template set v1, NTF-001). Vietnamese-first: every template exists
/// in "vi" and "en" and is rendered in the user's stored locale (default "vi") at SEND time, so locale changes
/// after enqueue still apply and one-time content never sits in logs. Bump <see cref="Version"/> and note the
/// change here when a template's wording changes materially.
/// </summary>
public static class NotificationEmailTemplates
{
    public const string Version = "1";

    public const string DefaultLocale = "vi";

    private const string Brand = "CoinBucket";

    public static bool IsSupportedLocale(string? locale) => locale is "vi" or "en";

    private static string AppLink(string? appUrl, string label) =>
        Uri.TryCreate(appUrl, UriKind.Absolute, out var uri) && (uri.Scheme == "https" || uri.Scheme == "http")
            ? $"<p><a href=\"{System.Net.WebUtility.HtmlEncode(uri.ToString())}\" style=\"color: #f59e0b;\">{label}</a></p>"
            : string.Empty;

    /// <summary>Returns the locale if supported, otherwise the Vietnamese default.</summary>
    public static string NormalizeLocale(string? locale) => IsSupportedLocale(locale) ? locale! : DefaultLocale;

    /// <param name="appUrl">Public URL of the web app (App:FrontendBaseUrl); the link is omitted when unknown.</param>
    public static EmailContent Welcome(
        string locale,
        string? displayName,
        string? antiPhishingCode,
        string? appUrl = null
    ) =>
        locale == "en"
            ? new EmailContent(
                Subject: "[CoinBucket] Welcome to CoinBucket",
                TextBody: PlainText(
                    """
                    Welcome to CoinBucket!

                    Your account is ready. Explore live prices, follow your favourite coins and build
                    your first watchlist today.

                    If you did not create this account, please contact our support team immediately.
                    """,
                    antiPhishingCode
                ),
                HtmlBody: Html(
                    "en",
                    "Welcome to CoinBucket",
                    $"""
                    <p>Welcome{GreetingName(displayName, "en")}!</p>
                    <p>Your account is ready. Explore live prices, follow your favourite coins and build
                    your first watchlist today.</p>
                    {AppLink(appUrl, "Open CoinBucket")}
                    <p>If you did not create this account, please contact our support team immediately.</p>
                    """,
                    antiPhishingCode
                )
            )
            : new EmailContent(
                Subject: "[CoinBucket] Chào mừng bạn đến với CoinBucket",
                TextBody: PlainText(
                    """
                    Chào mừng bạn đến với CoinBucket!

                    Tài khoản của bạn đã sẵn sàng. Khám phá giá trực tiếp, theo dõi các đồng tiền yêu thích
                    và tạo danh sách theo dõi đầu tiên của bạn ngay hôm nay.

                    Nếu bạn không tạo tài khoản này, vui lòng liên hệ bộ phận hỗ trợ của chúng tôi ngay lập tức.
                    """,
                    antiPhishingCode
                ),
                HtmlBody: Html(
                    "vi",
                    "Chào mừng bạn đến với CoinBucket",
                    $"""
                    <p>Xin chào{GreetingName(displayName, "vi")}!</p>
                    <p>Tài khoản của bạn đã sẵn sàng. Khám phá giá trực tiếp, theo dõi các đồng tiền yêu thích
                    và tạo danh sách theo dõi đầu tiên của bạn ngay hôm nay.</p>
                    {AppLink(appUrl, "Mở CoinBucket")}
                    <p>Nếu bạn không tạo tài khoản này, vui lòng liên hệ bộ phận hỗ trợ của chúng tôi ngay lập tức.</p>
                    """,
                    antiPhishingCode
                )
            );

    public static EmailContent SecurityAlert(
        string locale,
        string? displayName,
        string title,
        string body,
        string? antiPhishingCode
    ) =>
        locale == "en"
            ? new EmailContent(
                Subject: $"[CoinBucket] Security alert: {title}",
                TextBody: PlainText(
                    $"""
                    Security alert on your CoinBucket account

                    {title}

                    {body}

                    If this was not you, change your password immediately and contact support.
                    """,
                    antiPhishingCode
                ),
                HtmlBody: Html(
                    "en",
                    Escape(title),
                    $"""
                    <p>Hello{GreetingName(displayName, "en")},</p>
                    <p><strong>{Escape(title)}</strong></p>
                    <p>{Escape(body)}</p>
                    <p>If this was not you, change your password immediately and contact support.</p>
                    """,
                    antiPhishingCode
                )
            )
            : new EmailContent(
                Subject: $"[CoinBucket] Cảnh báo bảo mật: {title}",
                TextBody: PlainText(
                    $"""
                    Cảnh báo bảo mật trên tài khoản CoinBucket của bạn

                    {title}

                    {body}

                    Nếu đây không phải là bạn, hãy đổi mật khẩu ngay lập tức và liên hệ bộ phận hỗ trợ.
                    """,
                    antiPhishingCode
                ),
                HtmlBody: Html(
                    "vi",
                    Escape(title),
                    $"""
                    <p>Xin chào{GreetingName(displayName, "vi")},</p>
                    <p><strong>{Escape(title)}</strong></p>
                    <p>{Escape(body)}</p>
                    <p>Nếu đây không phải là bạn, hãy đổi mật khẩu ngay lập tức và liên hệ bộ phận hỗ trợ.</p>
                    """,
                    antiPhishingCode
                )
            );

    public static EmailContent KycStatusChanged(
        string locale,
        string? displayName,
        string statusTitle,
        string? detail,
        string? antiPhishingCode
    ) =>
        locale == "en"
            ? new EmailContent(
                Subject: $"[CoinBucket] Identity verification: {statusTitle}",
                TextBody: PlainText(
                    $"""
                    Your identity verification status changed

                    New status: {statusTitle}
                    {(string.IsNullOrWhiteSpace(detail) ? "" : detail + "\n")}

                    Open the app to review the details of your verification.
                    """,
                    antiPhishingCode
                ),
                HtmlBody: Html(
                    "en",
                    "Identity verification update",
                    $"""
                    <p>Hello{GreetingName(displayName, "en")},</p>
                    <p>The status of your identity verification changed:</p>
                    <p><strong>{Escape(statusTitle)}</strong></p>
                    {(string.IsNullOrWhiteSpace(detail) ? "" : $"<p>{Escape(detail)}</p>")}
                    <p>Open the app to review the details of your verification.</p>
                    """,
                    antiPhishingCode
                )
            )
            : new EmailContent(
                Subject: $"[CoinBucket] Xác minh danh tính: {statusTitle}",
                TextBody: PlainText(
                    $"""
                    Trạng thái xác minh danh tính của bạn đã thay đổi

                    Trạng thái mới: {statusTitle}
                    {(string.IsNullOrWhiteSpace(detail) ? "" : detail + "\n")}

                    Mở ứng dụng để xem chi tiết xác minh của bạn.
                    """,
                    antiPhishingCode
                ),
                HtmlBody: Html(
                    "vi",
                    "Cập nhật xác minh danh tính",
                    $"""
                    <p>Xin chào{GreetingName(displayName, "vi")},</p>
                    <p>Trạng thái xác minh danh tính của bạn đã thay đổi:</p>
                    <p><strong>{Escape(statusTitle)}</strong></p>
                    {(string.IsNullOrWhiteSpace(detail) ? "" : $"<p>{Escape(detail)}</p>")}
                    <p>Mở ứng dụng để xem chi tiết xác minh của bạn.</p>
                    """,
                    antiPhishingCode
                )
            );

    public static EmailContent KycExpiring(
        string locale,
        string? displayName,
        string title,
        string body,
        string? antiPhishingCode
    ) =>
        locale == "en"
            ? new EmailContent(
                Subject: $"[CoinBucket] Identity verification expiring: {title}",
                TextBody: PlainText(
                    $"""
                    Your identity verification will expire soon

                    {title}

                    {body}

                    Open the app to re-verify and keep your limits.
                    """,
                    antiPhishingCode
                ),
                HtmlBody: Html(
                    "en",
                    "Identity verification expiring",
                    $"""
                    <p>Hello{GreetingName(displayName, "en")},</p>
                    <p>Your identity verification will expire soon.</p>
                    <p><strong>{Escape(title)}</strong></p>
                    <p>{Escape(body)}</p>
                    <p>Open the app to re-verify and keep your limits.</p>
                    """,
                    antiPhishingCode
                )
            )
            : new EmailContent(
                Subject: $"[CoinBucket] Xác minh danh tính sắp hết hạn: {title}",
                TextBody: PlainText(
                    $"""
                    Xác minh danh tính của bạn sắp hết hạn

                    {title}

                    {body}

                    Mở ứng dụng để xác minh lại và giữ nguyên hạn mức.
                    """,
                    antiPhishingCode
                ),
                HtmlBody: Html(
                    "vi",
                    "Xác minh danh tính sắp hết hạn",
                    $"""
                    <p>Xin chào{GreetingName(displayName, "vi")},</p>
                    <p>Xác minh danh tính của bạn sắp hết hạn.</p>
                    <p><strong>{Escape(title)}</strong></p>
                    <p>{Escape(body)}</p>
                    <p>Mở ứng dụng để xác minh lại và giữ nguyên hạn mức.</p>
                    """,
                    antiPhishingCode
                )
            );

    public static EmailContent KycExpired(
        string locale,
        string? displayName,
        string title,
        string body,
        string? antiPhishingCode
    ) =>
        locale == "en"
            ? new EmailContent(
                Subject: $"[CoinBucket] Identity verification expired: {title}",
                TextBody: PlainText(
                    $"""
                    Your identity verification expired

                    {title}

                    {body}

                    Open the app to verify again and restore your limits.
                    """,
                    antiPhishingCode
                ),
                HtmlBody: Html(
                    "en",
                    "Identity verification expired",
                    $"""
                    <p>Hello{GreetingName(displayName, "en")},</p>
                    <p>Your identity verification expired and your tier was updated.</p>
                    <p><strong>{Escape(title)}</strong></p>
                    <p>{Escape(body)}</p>
                    <p>Open the app to verify again and restore your limits.</p>
                    """,
                    antiPhishingCode
                )
            )
            : new EmailContent(
                Subject: $"[CoinBucket] Xác minh danh tính đã hết hạn: {title}",
                TextBody: PlainText(
                    $"""
                    Xác minh danh tính của bạn đã hết hạn

                    {title}

                    {body}

                    Mở ứng dụng để xác minh lại và khôi phục hạn mức.
                    """,
                    antiPhishingCode
                ),
                HtmlBody: Html(
                    "vi",
                    "Xác minh danh tính đã hết hạn",
                    $"""
                    <p>Xin chào{GreetingName(displayName, "vi")},</p>
                    <p>Xác minh danh tính của bạn đã hết hạn và hạng tài khoản đã được cập nhật.</p>
                    <p><strong>{Escape(title)}</strong></p>
                    <p>{Escape(body)}</p>
                    <p>Mở ứng dụng để xác minh lại và khôi phục hạn mức.</p>
                    """,
                    antiPhishingCode
                )
            );

    /// <summary>Price-alert template (placeholder for GRW-001): title is the headline, body the detail.</summary>
    public static EmailContent PriceAlert(
        string locale,
        string? displayName,
        string title,
        string body,
        string? antiPhishingCode
    ) =>
        locale == "en"
            ? new EmailContent(
                Subject: $"[CoinBucket] Price alert: {title}",
                TextBody: PlainText(
                    $"""
                    Price alert triggered

                    {title}

                    {body}

                    You can manage your price alerts in the app.
                    """,
                    antiPhishingCode
                ),
                HtmlBody: Html(
                    "en",
                    Escape(title),
                    $"""
                    <p>Hello{GreetingName(displayName, "en")},</p>
                    <p><strong>{Escape(title)}</strong></p>
                    <p>{Escape(body)}</p>
                    <p>You can manage your price alerts in the app.</p>
                    """,
                    antiPhishingCode
                )
            )
            : new EmailContent(
                Subject: $"[CoinBucket] Cảnh báo giá: {title}",
                TextBody: PlainText(
                    $"""
                    Cảnh báo giá đã được kích hoạt

                    {title}

                    {body}

                    Bạn có thể quản lý cảnh báo giá của mình trong ứng dụng.
                    """,
                    antiPhishingCode
                ),
                HtmlBody: Html(
                    "vi",
                    Escape(title),
                    $"""
                    <p>Xin chào{GreetingName(displayName, "vi")},</p>
                    <p><strong>{Escape(title)}</strong></p>
                    <p>{Escape(body)}</p>
                    <p>Bạn có thể quản lý cảnh báo giá của mình trong ứng dụng.</p>
                    """,
                    antiPhishingCode
                )
            );

    /// <summary>Greeting fragment with the caller's name, or a generic greeting when the name is unknown.</summary>
    private static string GreetingName(string? displayName, string locale)
    {
        var name = displayName?.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        return locale == "en" ? $" {Escape(name)}" : $" <strong>{Escape(name)}</strong>";
    }

    private static string PlainText(string body, string? antiPhishingCode) =>
        new StringBuilder()
            .AppendLine(body.TrimEnd())
            .Append(
                string.IsNullOrWhiteSpace(antiPhishingCode)
                    ? string.Empty
                    : $"""

                    --------------------
                    Your anti-phishing code: {antiPhishingCode}
                    If this email does not show your code, it is not from CoinBucket.
                    / Mã chống lừa đảo của bạn: {antiPhishingCode}
                    Nếu email này không hiển thị mã của bạn, nó không phải từ CoinBucket.
                    """
            )
            .AppendLine()
            .AppendLine("--")
            .Append(Brand)
            .ToString();

    private static string Html(string locale, string heading, string body, string? antiPhishingCode) =>
        $"""
            <!doctype html>
            <html lang="{locale}">
            <body style="font-family: Arial, Helvetica, sans-serif; max-width: 560px; margin: 0 auto; color: #1f2937;">
              <h2 style="border-bottom: 1px solid #e5e7eb; padding-bottom: 8px;">{Brand} &mdash; {heading}</h2>
              {body}
              {(string.IsNullOrWhiteSpace(antiPhishingCode)
                    ? string.Empty
                    : $"""
                      <p style="background: #fef3c7; border: 1px solid #f59e0b; border-radius: 4px; padding: 10px; font-size: 13px; margin-top: 24px;">
                        {Escape(antiPhishingCode)} &mdash; mã chống lừa đảo của bạn / your anti-phishing code.<br />
                        Nếu email này không hiển thị mã này, nó không phải từ CoinBucket /
                        if this email does not show this code, it is not from CoinBucket.
                      </p>
                      """)}
              <p style="color: #6b7280; font-size: 12px; margin-top: 24px;">
                Đây là email tự động, vui lòng không trả lời / This is an automated email, please do not reply.
              </p>
            </body>
            </html>
            """;

    private static string Escape(string value) =>
        value
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal);
}
