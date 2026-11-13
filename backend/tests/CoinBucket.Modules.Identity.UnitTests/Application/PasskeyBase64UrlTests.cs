using System.Security.Cryptography;
using CoinBucket.Modules.Identity.Application.Auth.Passkeys;

namespace CoinBucket.Modules.Identity.UnitTests.Application;

public class PasskeyBase64UrlTests
{
    [Fact]
    public void Encode_produces_url_safe_unpadded_output()
    {
        // 0xFB 0xFF 0xBF maps to base64 "+/+/" — both URL-unsafe characters, no padding needed (3 bytes = 4 chars).
        var encoded = PasskeyBase64Url.Encode([0xFB, 0xFF, 0xBF]);

        encoded.ShouldBe("-_-_");
        encoded.ShouldNotContain('=');
        encoded.ShouldNotContain('+');
        encoded.ShouldNotContain('/');
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    public void Round_trip_preserves_bytes_for_various_lengths(int length)
    {
        var bytes = RandomNumberGenerator.GetBytes(length);

        PasskeyBase64Url.Decode(PasskeyBase64Url.Encode(bytes)).ShouldBe(bytes);
    }

    [Fact]
    public void Round_trip_with_known_synthetic_challenge()
    {
        // Synthetic WebAuthn-style challenge: 32 random bytes encoded like a browser would.
        var challenge = Convert.FromHexString("3fd8a7c1e2b64d0591cf7a23b8e401d6c5a9f2e70b41d83c6a95e0f712bc48da");

        var encoded = PasskeyBase64Url.Encode(challenge);
        encoded.ShouldBe("P9inweK2TQWRz3ojuOQB1sWp8ucLQdg8apXg9xK8SNo");

        PasskeyBase64Url.Decode(encoded).ShouldBe(challenge);
    }

    [Fact]
    public void Decode_accepts_standard_base64url_alphabet_only()
    {
        PasskeyBase64Url.Decode("YWJj").ShouldBe("abc"u8.ToArray());
        PasskeyBase64Url.Decode("").ShouldBe([]);
        PasskeyBase64Url.Decode("YQ").ShouldBe("a"u8.ToArray()); // 2 chars -> 1 byte, no padding
    }

    [Theory]
    [InlineData("a")] // impossible length % 4 == 1
    [InlineData("ab=")] // padding characters not allowed
    [InlineData("ab+/")] // base64 alphabet not allowed
    [InlineData("ab c")] // whitespace not allowed
    public void Decode_rejects_malformed_input(string value)
    {
        var threw = Record.Exception(() => PasskeyBase64Url.Decode(value));
        threw.ShouldNotBeNull();
        threw.ShouldBeOfType<FormatException>();
    }

    [Fact]
    public void TryDecode_reports_failure_without_throwing()
    {
        PasskeyBase64Url.TryDecode("a", out var bytes).ShouldBeFalse();
        bytes.ShouldBeEmpty();

        PasskeyBase64Url.TryDecode("YWJj", out var ok).ShouldBeTrue();
        ok.ShouldBe("abc"u8.ToArray());
    }
}
