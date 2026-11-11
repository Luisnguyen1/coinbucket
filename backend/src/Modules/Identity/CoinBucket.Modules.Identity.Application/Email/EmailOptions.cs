namespace CoinBucket.Modules.Identity.Application.Email;

/// <summary>
/// Email delivery settings, bound from the "Email" configuration section. The code defaults target
/// local development: Mailpit (docker compose) on localhost:1025 with a no-reply sender, so the API
/// works without touching appsettings. Production overrides Host/Port/Username/Password via env vars.
/// </summary>
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public SmtpOptions Smtp { get; init; } = new();

    /// <summary>Base URL of the frontend, used to build action links (verify email, reset password).</summary>
    public string FrontendBaseUrl { get; init; } = "http://localhost:5173";
}

public sealed class SmtpOptions
{
    public string Host { get; init; } = "localhost";

    public int Port { get; init; } = 1025;

    public string? Username { get; init; }

    public string? Password { get; init; }

    public string From { get; init; } = "no-reply@coinbucket.localhost";

    public string FromName { get; init; } = "CoinBucket";
}
