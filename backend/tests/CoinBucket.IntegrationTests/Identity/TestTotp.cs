using System.Security.Cryptography;
using System.Text;

namespace CoinBucket.IntegrationTests.Identity;

/// <summary>
/// Minimal RFC 6238 TOTP (SHA-1, 6 digits, 30s) used by the test suite to act as the user's
/// authenticator app. Kept local so the test project needs no extra packages.
/// </summary>
internal static class TestTotp
{
    public static string Compute(string base32Secret, DateTimeOffset? at = null)
    {
        var seconds = (at ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        var counter = (ulong)(seconds / 30);
        return Compute(Base32Decode(base32Secret), counter);
    }

    private static string Compute(byte[] key, ulong counter)
    {
        var counterBytes = new byte[8];
        for (var i = 7; i >= 0; i--)
        {
            counterBytes[i] = (byte)(counter & 0xff);
            counter >>= 8;
        }

        using var hmac = new HMACSHA1(key);
        var hash = hmac.ComputeHash(counterBytes);
        var offset = hash[^1] & 0x0f;
        var binary =
            ((hash[offset] & 0x7f) << 24)
            | ((hash[offset + 1] & 0xff) << 16)
            | ((hash[offset + 2] & 0xff) << 8)
            | (hash[offset + 3] & 0xff);
        return (binary % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static byte[] Base32Decode(string value)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = 0;
        var bitsLeft = 0;
        var output = new List<byte>();
        foreach (var c in value.TrimEnd('='))
        {
            var idx = alphabet.IndexOf(char.ToUpperInvariant(c));
            if (idx < 0)
            {
                continue;
            }

            bits = (bits << 5) | idx;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                bitsLeft -= 8;
                output.Add((byte)((bits >> bitsLeft) & 0xff));
            }
        }

        return [.. output];
    }

    /// <summary>Extracts the base32 secret from an otpauth URI.</summary>
    public static string SecretFromOtpauthUri(string uri)
    {
        var query = uri[(uri.IndexOf('?') + 1)..];
        var secret = query.Split('&').Single(p => p.StartsWith("secret=", StringComparison.Ordinal))[7..];
        return secret;
    }
}
