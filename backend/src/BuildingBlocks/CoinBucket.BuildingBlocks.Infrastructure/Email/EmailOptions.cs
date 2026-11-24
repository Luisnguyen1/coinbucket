using System.ComponentModel.DataAnnotations;

namespace CoinBucket.BuildingBlocks.Infrastructure.Email;

public enum EmailProvider
{
    Smtp,
    InMemory,
    Log,
}

public enum SmtpSecureSocket
{
    None,
    StartTls,
    SslOnConnect,
}

public sealed class SmtpOptions
{
    public string Host { get; set; } = string.Empty;

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    public SmtpSecureSocket SecureSocket { get; set; } = SmtpSecureSocket.StartTls;

    public string? Username { get; set; }

    public string? Password { get; set; }
}

public sealed class EmailOptions : IValidatableObject
{
    public const string SectionName = "Email";

    public EmailProvider Provider { get; set; } = EmailProvider.Log;

    [Required, EmailAddress]
    public string FromAddress { get; set; } = string.Empty;

    public string FromName { get; set; } = "CoinBucket";

    public SmtpOptions Smtp { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Provider != EmailProvider.Smtp)
        {
            yield break;
        }

        if (string.IsNullOrWhiteSpace(Smtp.Host))
        {
            yield return new ValidationResult("Email:Smtp:Host is required when Provider is Smtp.", [nameof(Smtp)]);
        }

        if (string.IsNullOrEmpty(Smtp.Username) != string.IsNullOrEmpty(Smtp.Password))
        {
            yield return new ValidationResult("Email:Smtp:Username and Password must be set together.", [nameof(Smtp)]);
        }
    }
}
