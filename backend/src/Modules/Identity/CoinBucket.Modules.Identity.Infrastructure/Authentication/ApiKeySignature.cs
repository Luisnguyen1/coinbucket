using System.Security.Cryptography;
using System.Text;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

internal static class ApiKeySignature
{
    public static string BuildCanonicalString(string timestamp, string method, string path, string? queryString, string body) =>
        $"{timestamp}{method.ToUpperInvariant()}{path}{queryString ?? string.Empty}{body}";

    public static string ComputeHex(ReadOnlySpan<byte> secret, string canonical)
    {
        var hash = HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static bool FixedEqualsHex(string expectedHex, string actualHex)
    {
        if (actualHex.Length != expectedHex.Length || actualHex.Length % 2 != 0)
        {
            return false;
        }

        byte[] expected;
        byte[] actual;
        try
        {
            expected = Convert.FromHexString(expectedHex);
            actual = Convert.FromHexString(actualHex);
        }
        catch (FormatException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
