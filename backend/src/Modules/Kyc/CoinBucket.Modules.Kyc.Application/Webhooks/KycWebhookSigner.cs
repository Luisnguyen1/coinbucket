using System.Security.Cryptography;
using System.Text;
using CoinBucket.Modules.Kyc.Application.Abstractions;

namespace CoinBucket.Modules.Kyc.Application.Webhooks;

/// <summary>
/// Webhook signature helper (KYC-002): HMAC-SHA256 of the raw request body with the shared secret from
/// <c>Kyc:WebhookSecret</c>, hex-encoded in the <c>X-Signature</c> header. Comparison is constant-time.
/// Lives in Application (pure BCL crypto) so unit tests can exercise it without the host.
/// </summary>
public static class KycWebhookSigner
{
    public const string SignatureHeader = "X-Signature";

    public static string Sign(string secret, ReadOnlySpan<byte> body)
    {
        var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body);
        return Convert.ToHexStringLower(signature);
    }

    /// <summary>Returns false when the secret is empty (webhook disabled) or the signature does not match.</summary>
    public static bool Verify(string secret, ReadOnlySpan<byte> body, string? signatureHeader)
    {
        if (string.IsNullOrEmpty(secret) || string.IsNullOrWhiteSpace(signatureHeader))
        {
            return false;
        }

        // Tolerate the common "sha256=&lt;hex&gt;" prefix some providers send.
        var provided = signatureHeader.Trim();
        if (provided.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
        {
            provided = provided["sha256=".Length..].Trim();
        }

        if (provided.Length != 64 || !provided.All(Uri.IsHexDigit))
        {
            return false;
        }

        var expected = Sign(secret, body);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(expected.ToUpperInvariant()),
            Encoding.ASCII.GetBytes(provided.ToUpperInvariant())
        );
    }

    /// <summary>Parses "approved" | "rejected" | "review" | "init" (case-insensitive).</summary>
    public static KycProviderOutcome ParseOutcome(string? outcome) =>
        (outcome ?? "").Trim().ToLowerInvariant() switch
        {
            "approved" => KycProviderOutcome.Approved,
            "rejected" => KycProviderOutcome.Rejected,
            "review" or "review_needed" => KycProviderOutcome.ReviewNeeded,
            _ => KycProviderOutcome.Init,
        };

    /// <summary>Lowercase wire form used in payloads and events.</summary>
    public static string ToWireForm(this KycProviderOutcome outcome) =>
        outcome switch
        {
            KycProviderOutcome.Approved => "approved",
            KycProviderOutcome.Rejected => "rejected",
            KycProviderOutcome.ReviewNeeded => "review_needed",
            _ => "init",
        };
}

/// <summary>Strongly-typed webhook payload the endpoint deserializes before any processing.</summary>
public sealed record KycWebhookPayload(string EventId, string ProviderReference, string Outcome, string? Reason);
