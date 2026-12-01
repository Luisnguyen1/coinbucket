using System.Text;

namespace CoinBucket.Modules.Identity.Application.Email;

/// <summary>
/// Transactional email templates, versioned in the repository (ACC-003). Every email is bilingual
/// Vietnamese-first with an English translation below, as plain-text and HTML alternatives of the
/// same message. Templates are only rendered at send time, so one-time tokens never appear in logs.
/// When the user set an anti-phishing code (SEC-004) it is rendered prominently at the top of every
/// email so spoofed mail without the code is easy to spot.
/// </summary>
public static class EmailTemplates
{
    private const string Brand = "CoinBucket";

    public static EmailContent VerificationEmail(
        string displayName,
        string verificationUrl,
        string? antiPhishingCode
    ) =>
        new(
            Subject: "[CoinBucket] Xác minh địa chỉ email / Verify your email address",
            TextBody: PlainText(
                AntiPhishingText(antiPhishingCode)
                    + $"""
                    Xin chào {displayName},

                    Bạn (hoặc ai đó đăng ký bằng email này) vừa tạo tài khoản CoinBucket.
                    Để xác minh địa chỉ email, hãy mở liên kết sau trong vòng 30 phút:

                    {verificationUrl}

                    Nếu bạn không thực hiện đăng ký này, chỉ cần bỏ qua email.

                    -----
                    Hello {displayName},

                    You (or someone signing up with this email address) just created a CoinBucket account.
                    To verify your email address, open the link below within 30 minutes:

                    {verificationUrl}

                    If you did not sign up, you can safely ignore this email.
                    """
            ),
            HtmlBody: Html(
                "Xác minh email / Verify your email",
                AntiPhishingHtml(antiPhishingCode)
                    + $"""
                    <p>Xin chào <strong>{Escape(displayName)}</strong>,</p>
                    <p>Bạn (hoặc ai đó đăng ký bằng email này) vừa tạo tài khoản CoinBucket.
                    Để xác minh địa chỉ email, hãy mở liên kết sau trong vòng 30 phút:</p>
                    <p><a href="{verificationUrl}">Xác minh email / Verify my email</a></p>
                    <p>Nếu bạn không thực hiện đăng ký này, chỉ cần bỏ qua email.</p>
                    <hr />
                    <p>Hello <strong>{Escape(displayName)}</strong>,</p>
                    <p>You (or someone signing up with this email address) just created a CoinBucket account.
                    To verify your email address, open the link below within 30 minutes:</p>
                    <p><a href="{verificationUrl}">Verify my email</a></p>
                    <p>If you did not sign up, you can safely ignore this email.</p>
                    """
            )
        );

    public static EmailContent PasswordResetEmail(string displayName, string resetUrl, string? antiPhishingCode) =>
        new(
            Subject: "[CoinBucket] Đặt lại mật khẩu / Reset your password",
            TextBody: PlainText(
                AntiPhishingText(antiPhishingCode)
                    + $"""
                    Xin chào {displayName},

                    Chúng tôi nhận được yêu cầu đặt lại mật khẩu cho tài khoản CoinBucket của bạn.
                    Liên kết sau chỉ dùng được một lần và hết hạn sau 30 phút:

                    {resetUrl}

                    Nếu bạn không yêu cầu đặt lại mật khẩu, hãy bỏ qua email này và không chia sẻ liên kết với bất kỳ ai.

                    -----
                    Hello {displayName},

                    We received a request to reset the password of your CoinBucket account.
                    The link below can be used only once and expires in 30 minutes:

                    {resetUrl}

                    If you did not request a password reset, ignore this email and never share this link with anyone.
                    """
            ),
            HtmlBody: Html(
                "Đặt lại mật khẩu / Reset your password",
                AntiPhishingHtml(antiPhishingCode)
                    + $"""
                    <p>Xin chào <strong>{Escape(displayName)}</strong>,</p>
                    <p>Chúng tôi nhận được yêu cầu đặt lại mật khẩu cho tài khoản CoinBucket của bạn.
                    Liên kết sau chỉ dùng được một lần và hết hạn sau 30 phút:</p>
                    <p><a href="{resetUrl}">Đặt lại mật khẩu / Reset my password</a></p>
                    <p>Nếu bạn không yêu cầu đặt lại mật khẩu, hãy bỏ qua email này và không chia sẻ liên kết với bất kỳ ai.</p>
                    <hr />
                    <p>Hello <strong>{Escape(displayName)}</strong>,</p>
                    <p>We received a request to reset the password of your CoinBucket account.
                    The link below can be used only once and expires in 30 minutes:</p>
                    <p><a href="{resetUrl}">Reset my password</a></p>
                    <p>If you did not request a password reset, ignore this email and never share this link with anyone.</p>
                    """
            )
        );

    /// <summary>Duplicate sign-up notice (ACC-005): no account is created and nothing is revealed to the caller.</summary>
    public static EmailContent AccountExistsEmail(string displayName, string loginUrl, string? antiPhishingCode) =>
        new(
            Subject: "[CoinBucket] Email này đã có tài khoản / This email already has an account",
            TextBody: PlainText(
                AntiPhishingText(antiPhishingCode)
                    + $"""
                    Xin chào {displayName},

                    Ai đó vừa thử tạo tài khoản CoinBucket bằng địa chỉ email này, nhưng tài khoản đã tồn tại.
                    Nếu là bạn, hãy đăng nhập tại:

                    {loginUrl}

                    Nếu bạn quên mật khẩu, hãy dùng chức năng "Quên mật khẩu" trên trang đăng nhập.

                    -----
                    Hello {displayName},

                    Someone just tried to sign up for CoinBucket with this email address, but the account already exists.
                    If this was you, sign in here:

                    {loginUrl}

                    If you forgot your password, use "Forgot password" on the sign-in page.
                    """
            ),
            HtmlBody: Html(
                "Email đã có tài khoản / Email already registered",
                AntiPhishingHtml(antiPhishingCode)
                    + $"""
                    <p>Xin chào <strong>{Escape(displayName)}</strong>,</p>
                    <p>Ai đó vừa thử tạo tài khoản CoinBucket bằng địa chỉ email này, nhưng tài khoản đã tồn tại.</p>
                    <p><a href="{loginUrl}">Đăng nhập / Sign in</a></p>
                    <p>Nếu bạn quên mật khẩu, hãy dùng chức năng "Quên mật khẩu" trên trang đăng nhập.</p>
                    <hr />
                    <p>Hello <strong>{Escape(displayName)}</strong>,</p>
                    <p>Someone just tried to sign up for CoinBucket with this email address, but the account already exists.</p>
                    <p><a href="{loginUrl}">Sign in</a></p>
                    <p>If you forgot your password, use "Forgot password" on the sign-in page.</p>
                    """
            )
        );

    /// <summary>Lockout notice (ACC-005): sent once when too many failed sign-ins trigger the lockout.</summary>
    public static EmailContent AccountLockedEmail(string displayName, string resetUrl, string? antiPhishingCode) =>
        new(
            Subject: "[CoinBucket] Tài khoản tạm khoá / Your account is temporarily locked",
            TextBody: PlainText(
                AntiPhishingText(antiPhishingCode)
                    + $"""
                    Xin chào {displayName},

                    Tài khoản của bạn tạm thời bị khoá sau quá nhiều lần đăng nhập sai.
                    Tài khoản sẽ tự mở khoá sau 15 phút, hoặc bạn có thể đặt lại mật khẩu ngay:

                    {resetUrl}

                    Nếu không phải bạn, hãy đặt lại mật khẩu và bật xác thực hai lớp.

                    -----
                    Hello {displayName},

                    Your account is temporarily locked after too many failed sign-in attempts.
                    It unlocks automatically after 15 minutes, or you can reset your password now:

                    {resetUrl}

                    If this was not you, reset your password and enable two-factor authentication.
                    """
            ),
            HtmlBody: Html(
                "Tài khoản tạm khoá / Account temporarily locked",
                AntiPhishingHtml(antiPhishingCode)
                    + $"""
                    <p>Xin chào <strong>{Escape(displayName)}</strong>,</p>
                    <p>Tài khoản của bạn tạm thời bị khoá sau quá nhiều lần đăng nhập sai.
                    Tài khoản sẽ tự mở khoá sau 15 phút, hoặc bạn có thể đặt lại mật khẩu ngay.</p>
                    <p><a href="{resetUrl}">Đặt lại mật khẩu / Reset my password</a></p>
                    <p>Nếu không phải bạn, hãy đặt lại mật khẩu và bật xác thực hai lớp.</p>
                    <hr />
                    <p>Hello <strong>{Escape(displayName)}</strong>,</p>
                    <p>Your account is temporarily locked after too many failed sign-in attempts.
                    It unlocks automatically after 15 minutes, or you can reset your password now.</p>
                    <p><a href="{resetUrl}">Reset my password</a></p>
                    <p>If this was not you, reset your password and enable two-factor authentication.</p>
                    """
            )
        );

    /// <summary>
    /// Security notice after a two-factor sign-in used a recovery code (SEC-001-BE2). Recovery codes are
    /// single-use; the email tells the owner how many are left and where to generate new ones.
    /// </summary>
    public static EmailContent RecoveryCodeUsedEmail(
        string displayName,
        int recoveryCodesLeft,
        string securityUrl,
        string? antiPhishingCode
    ) =>
        new(
            Subject: "[CoinBucket] Mã khôi phục đã được dùng / Recovery code used",
            TextBody: PlainText(
                AntiPhishingText(antiPhishingCode)
                    + $"""
                    Xin chào {displayName},

                    Một mã khôi phục đã được dùng để đăng nhập vào tài khoản CoinBucket của bạn.
                    Bạn còn {recoveryCodesLeft} mã khôi phục. Mỗi mã chỉ dùng được một lần.

                    Nếu đây là bạn, bạn có thể bỏ qua email này.
                    Nếu KHÔNG phải là bạn, hãy đổi mật khẩu ngay và tạo lại mã khôi phục:
                    {securityUrl}

                    -----
                    Hello {displayName},

                    A recovery code was used to sign in to your CoinBucket account.
                    You have {recoveryCodesLeft} recovery codes left. Each code can be used only once.

                    If this was you, you can safely ignore this email.
                    If this was NOT you, change your password now and regenerate your recovery codes:
                    {securityUrl}
                    """
            ),
            HtmlBody: Html(
                "Mã khôi phục đã được dùng / Recovery code used",
                AntiPhishingHtml(antiPhishingCode)
                    + $"""
                    <p>Xin chào <strong>{Escape(displayName)}</strong>,</p>
                    <p>Một mã khôi phục đã được dùng để đăng nhập vào tài khoản CoinBucket của bạn.
                    Bạn còn <strong>{recoveryCodesLeft}</strong> mã khôi phục. Mỗi mã chỉ dùng được một lần.</p>
                    <p>Nếu đây là bạn, bạn có thể bỏ qua email này.</p>
                    <p><strong>Nếu KHÔNG phải là bạn / If this was NOT you:</strong></p>
                    <p><a href="{securityUrl}">Đổi mật khẩu và tạo lại mã khôi phục / Change password and regenerate codes</a></p>
                    <hr />
                    <p>Hello <strong>{Escape(displayName)}</strong>,</p>
                    <p>A recovery code was used to sign in to your CoinBucket account.
                    You have <strong>{recoveryCodesLeft}</strong> recovery codes left. Each code can be used only once.</p>
                    <p>If this was you, you can safely ignore this email.</p>
                    <p><a href="{securityUrl}">Change password and regenerate codes</a></p>
                    """
            )
        );

    /// <summary>New-device sign-in alert (SEC-003). Links let the user act when it was not them.</summary>
    public static EmailContent NewDeviceLoginEmail(
        string displayName,
        string deviceName,
        string browser,
        string os,
        string? ip,
        DateTimeOffset atUtc,
        string changePasswordUrl,
        string manageSessionsUrl,
        string? antiPhishingCode
    ) =>
        new(
            Subject: "[CoinBucket] Đăng nhập từ thiết bị mới / New device sign-in",
            TextBody: PlainText(
                AntiPhishingText(antiPhishingCode)
                    + $"""
                    Xin chào {displayName},

                    Tài khoản CoinBucket của bạn vừa được đăng nhập thành công từ một thiết bị chưa từng thấy:

                    Thiết bị / Device: {deviceName}
                    Trình duyệt / Browser: {browser}
                    Hệ điều hành / OS: {os}
                    Địa chỉ IP / IP address: {ip ?? "không rõ / unknown"}
                    Thời gian / Time (UTC): {atUtc:yyyy-MM-dd HH:mm} UTC

                    Nếu đây là bạn, bạn có thể bỏ qua email này.
                    Nếu KHÔNG phải là bạn:
                      1. Đổi mật khẩu ngay: {changePasswordUrl}
                      2. Thu hồi tất cả phiên đăng nhập: {manageSessionsUrl}

                    -----
                    Hello {displayName},

                    Your CoinBucket account was just signed in to from a device we have not seen before:

                    Device: {deviceName}
                    Browser: {browser}
                    OS: {os}
                    IP address: {ip ?? "unknown"}
                    Time (UTC): {atUtc:yyyy-MM-dd HH:mm} UTC

                    If this was you, you can safely ignore this email.
                    If this was NOT you:
                      1. Change your password now: {changePasswordUrl}
                      2. Revoke all other sessions: {manageSessionsUrl}
                    """
            ),
            HtmlBody: Html(
                "Đăng nhập từ thiết bị mới / New device sign-in",
                AntiPhishingHtml(antiPhishingCode)
                    + $"""
                    <p>Xin chào <strong>{Escape(displayName)}</strong>,</p>
                    <p>Tài khoản CoinBucket của bạn vừa được đăng nhập thành công từ một thiết bị chưa từng thấy /
                    Your CoinBucket account was just signed in to from a device we have not seen before:</p>
                    <table style="border-collapse: collapse; margin: 8px 0;">
                      <tr><td style="padding: 2px 12px 2px 0;">Thiết bị / Device</td><td><strong>{Escape(
                        deviceName
                    )}</strong></td></tr>
                      <tr><td style="padding: 2px 12px 2px 0;">Trình duyệt / Browser</td><td><strong>{Escape(
                        browser
                    )}</strong></td></tr>
                      <tr><td style="padding: 2px 12px 2px 0;">Hệ điều hành / OS</td><td><strong>{Escape(
                        os
                    )}</strong></td></tr>
                      <tr><td style="padding: 2px 12px 2px 0;">Địa chỉ IP / IP address</td><td><strong>{Escape(
                        ip ?? "không rõ / unknown"
                    )}</strong></td></tr>
                      <tr><td style="padding: 2px 12px 2px 0;">Thời gian / Time</td><td><strong>{atUtc:yyyy-MM-dd HH:mm} UTC</strong></td></tr>
                    </table>
                    <p>Nếu đây là bạn, bạn có thể bỏ qua email này. / If this was you, you can safely ignore this email.</p>
                    <p><strong>Nếu KHÔNG phải là bạn / If this was NOT you:</strong></p>
                    <ol>
                      <li><a href="{changePasswordUrl}">Đổi mật khẩu ngay / Change my password now</a></li>
                      <li><a href="{manageSessionsUrl}">Thu hồi tất cả phiên đăng nhập / Revoke all sessions</a></li>
                    </ol>
                    """
            )
        );

    /// <summary>Anti-phishing banner for the plain-text alternative (SEC-004). Empty when no code is set.</summary>
    private static string AntiPhishingText(string? code) =>
        string.IsNullOrEmpty(code) ? string.Empty : $"Mã chống lừa đảo / Anti-phishing code: {code}\n\n";

    /// <summary>Anti-phishing banner for the HTML alternative (SEC-004). Empty when no code is set.</summary>
    private static string AntiPhishingHtml(string? code) =>
        string.IsNullOrEmpty(code)
            ? string.Empty
            : $"""
                <div style="border: 2px solid #f59e0b; background: #fffbeb; border-radius: 6px; padding: 10px 14px; margin-bottom: 16px;">
                  <strong>Mã chống lừa đảo / Anti-phishing code: {Escape(code)}</strong>
                </div>
                """;

    private static string PlainText(string body) =>
        new StringBuilder().AppendLine(body.TrimEnd()).AppendLine().AppendLine("--").Append(Brand).ToString();

    private static string Html(string heading, string body) =>
        $"""
            <!doctype html>
            <html lang="vi">
            <body style="font-family: Arial, Helvetica, sans-serif; max-width: 560px; margin: 0 auto; color: #1f2937;">
              <h2 style="border-bottom: 1px solid #e5e7eb; padding-bottom: 8px;">{Brand} &mdash; {heading}</h2>
              {body}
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
