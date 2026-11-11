using System.Text;

namespace CoinBucket.Modules.Identity.Application.Email;

/// <summary>
/// Transactional email templates, versioned in the repository (ACC-003). Every email is bilingual
/// Vietnamese-first with an English translation below, as plain-text and HTML alternatives of the
/// same message. Templates are only rendered at send time, so one-time tokens never appear in logs.
/// </summary>
public static class EmailTemplates
{
    private const string Brand = "CoinBucket";

    public static EmailContent VerificationEmail(string displayName, string verificationUrl) =>
        new(
            Subject: "[CoinBucket] Xác minh địa chỉ email / Verify your email address",
            TextBody: PlainText(
                $"""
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
                $"""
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

    public static EmailContent PasswordResetEmail(string displayName, string resetUrl) =>
        new(
            Subject: "[CoinBucket] Đặt lại mật khẩu / Reset your password",
            TextBody: PlainText(
                $"""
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
                $"""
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
