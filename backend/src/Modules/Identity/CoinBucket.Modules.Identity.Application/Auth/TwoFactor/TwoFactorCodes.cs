using System.Security.Cryptography;
using CoinBucket.Modules.Identity.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using OtpNet;

namespace CoinBucket.Modules.Identity.Application.Auth.TwoFactor;

/// <summary>
/// Generates and verifies TOTP secrets/codes and recovery codes (SEC-001). Recovery codes are random
/// 12-hex-char tokens stored only as SHA-256 hashes; the TOTP secret is stored encrypted at rest.
/// </summary>
public static class TwoFactorCodes
{
    public const int RecoveryCodeCount = 10;
    public const int RecoveryCodeEntropyBytes = 6; // 48 bits per code

    /// <summary>Base32-encoded 160-bit TOTP secret for authenticator apps.</summary>
    public static string GenerateSecret() => Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20));

    public static IReadOnlyList<string> GenerateRecoveryCodes(int count = RecoveryCodeCount)
    {
        var codes = new string[count];
        for (var i = 0; i < count; i++)
        {
            var bytes = RandomNumberGenerator.GetBytes(RecoveryCodeEntropyBytes);
            codes[i] = FormatRecoveryCode(Convert.ToHexString(bytes));
        }

        return codes;
    }

    public static string NormalizeRecoveryCode(string code) =>
        code.Trim().ToUpperInvariant().Replace("-", "", StringComparison.Ordinal);

    public static string HashRecoveryCode(string normalizedCode) =>
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(normalizedCode)));

    /// <summary>Builds the otpauth:// URI encoded into the setup QR code.</summary>
    public static string BuildOtpauthUri(string secret, string email) =>
        $"otpauth://totp/{Uri.EscapeDataString($"CoinBucket:{email}")}"
        + $"?secret={secret}&issuer=CoinBucket&algorithm=SHA1&digits=6&period=30";

    private static string FormatRecoveryCode(string hex) =>
        hex.Length == 12 ? $"{hex[..4]}-{hex[4..8]}-{hex[8..12]}" : hex;

    public static bool Verify(string? secret, string code)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            return false;
        }
        try
        {
            var totp = new Totp(Base32Encoding.ToBytes(secret));
            return totp.VerifyTotp(
                code.Trim().Replace(" ", "", StringComparison.Ordinal),
                out _,
                new VerificationWindow(1, 1)
            );
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>Verifies 6-digit TOTP codes against a user's encrypted secret (one step of drift allowed).</summary>
public sealed class TotpVerifier
{
    private static readonly VerificationWindow SteppedWindow = new(1, 1); // accept the previous and next 30s step

    public bool Verify(string? secret, string code)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            return false;
        }

        try
        {
            var totp = new Totp(Base32Encoding.ToBytes(secret));
            return totp.VerifyTotp(code.Trim().Replace(" ", "", StringComparison.Ordinal), out _, SteppedWindow);
        }
        catch (FormatException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
