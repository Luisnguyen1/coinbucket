namespace CoinBucket.BuildingBlocks.Infrastructure.Logging;

/// <summary>Masks personal data before it reaches logs.</summary>
public static class PiiMasker
{
    /// <summary>Masks the local part: <c>alice@example.com</c> becomes <c>a***@example.com</c>.</summary>
    public static string MaskEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return "***";
        }

        var at = email.IndexOf('@');
        if (at <= 0 || at == email.Length - 1)
        {
            return "***";
        }

        var local = email[..at];
        var maskedLocal = local.Length > 1 ? $"{local[0]}***" : "***";
        return $"{maskedLocal}{email[at..]}";
    }
}
