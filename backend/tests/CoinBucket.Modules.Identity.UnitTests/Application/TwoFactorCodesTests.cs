using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Auth.TwoFactor;
using OtpNet;

namespace CoinBucket.Modules.Identity.UnitTests.Application;

/// <summary>Identity (rot-13) protector stand-in: proves verify logic without Data Protection.</summary>
internal sealed class FakeSecretProtector : ISecretProtector
{
    public string Protect(string plain) =>
        new(
            plain
                .Select(c =>
                    (char)(c <= 'Z' && c >= 'A' || c >= 'a' && c <= 'z' ? c + (char.IsUpper(c) ? 32 : -32) : c)
                )
                .ToArray()
        );

    public string? TryUnprotect(string cipher) => cipher.Length == 0 ? null : Protect(cipher);
}

public class TwoFactorCodesTests
{
    [Fact]
    public void Generated_secret_is_valid_base32_for_authenticator_apps()
    {
        var secret = TwoFactorCodes.GenerateSecret();

        secret.Length.ShouldBe(32); // 160 bits, base32
        Should.NotThrow(() => Base32Encoding.ToBytes(secret));
    }

    [Fact]
    public void Recovery_codes_are_ten_unique_groups_of_four_hex_chars()
    {
        var codes = TwoFactorCodes.GenerateRecoveryCodes();

        codes.Count.ShouldBe(10);
        codes.Distinct().Count().ShouldBe(10);
        // 12 hex chars in three groups of four, separated by dashes (14 chars rendered).
        codes.ShouldAllBe(c => c.Length == 14 && c.Split('-').Length == 3 && c.Split('-').All(g => g.Length == 4));
    }

    [Fact]
    public void Recovery_code_normalization_and_hashing_are_stable()
    {
        var normalized = TwoFactorCodes.NormalizeRecoveryCode(" abcd-efgh-ijkl ");
        normalized.ShouldBe("ABCDEFGHIJKL");

        TwoFactorCodes.HashRecoveryCode(normalized).ShouldBe(TwoFactorCodes.HashRecoveryCode("ABCDEFGHIJKL"));
        TwoFactorCodes.HashRecoveryCode(normalized).ShouldNotBe(TwoFactorCodes.HashRecoveryCode("ABCDEFGHIJKM"));
    }

    [Fact]
    public void Otpauth_uri_encodes_secret_and_issuer()
    {
        var uri = TwoFactorCodes.BuildOtpauthUri("JBSWY3DPEHPK3PXP", "alice@example.com");

        uri.ShouldStartWith("otpauth://totp/");
        uri.ShouldContain("secret=JBSWY3DPEHPK3PXP");
        uri.ShouldContain("issuer=CoinBucket");
        uri.ShouldContain(Uri.EscapeDataString("CoinBucket:alice@example.com"));
    }

    [Fact]
    public void TotpVerifier_accepts_the_current_code_and_rejects_wrong_ones()
    {
        var protector = new FakeSecretProtector();
        var verifier = new TotpVerifier(protector);
        var secret = TwoFactorCodes.GenerateSecret();
        var encrypted = protector.Protect(secret);

        var totp = new Totp(Base32Encoding.ToBytes(secret));
        var current = totp.ComputeTotp(DateTimeOffset.UtcNow.UtcDateTime);
        var wrong = current == "000000" ? "000001" : "000000"; // deterministic wrong code

        verifier.Verify(encrypted, current).ShouldBeTrue();
        verifier.Verify(encrypted, wrong).ShouldBeFalse();
        verifier.Verify(encrypted, "").ShouldBeFalse();
        verifier.Verify(null, current).ShouldBeFalse();
        verifier.Verify("not-cipher-data!", current).ShouldBeFalse();
    }
}
