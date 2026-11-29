using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.UnitTests.Domain;

public class SecurityEntitiesTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Two_factor_lifecycle_sets_secret_confirms_and_clears()
    {
        var user = User.Create("alice@example.com", "Alice", Now);

        user.SetTwoFactorSecret("cipher");
        user.TwoFactorSecret.ShouldBe("cipher");
        user.TwoFactorEnabled.ShouldBeFalse();

        user.EnableTwoFactor();
        user.TwoFactorEnabled.ShouldBeTrue();

        user.DisableTwoFactor();
        user.TwoFactorEnabled.ShouldBeFalse();
        user.TwoFactorSecret.ShouldBeNull();
    }

    [Fact]
    public void SetAntiPhishingCode_stores_the_trimmed_code()
    {
        var user = User.Create("alice@example.com", "Alice", Now);

        user.SetAntiPhishingCode("  coffee123  ", DateTimeOffset.UtcNow);

        user.AntiPhishingCode.ShouldBe("coffee123");
    }

    [Fact]
    public void RecoveryCode_is_single_use()
    {
        var code = RecoveryCode.Issue(Guid.NewGuid(), "hash", Now);

        code.IsUsed.ShouldBeFalse();
        code.MarkUsed(Now.AddMinutes(1));
        code.IsUsed.ShouldBeTrue();
        code.MarkUsed(Now.AddMinutes(2)); // idempotent
        code.UsedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void RefreshToken_keeps_device_metadata_across_rotation()
    {
        var device = new DeviceMetadata("Windows PC", "Chrome", "Windows", "203.0.113.10", "FP");
        var sessionId = Guid.CreateVersion7();
        var token = RefreshToken.Issue(Guid.NewGuid(), sessionId, "hash", Now, TimeSpan.FromDays(7), device);

        token.SessionId.ShouldBe(sessionId);

        token.DeviceName.ShouldBe("Windows PC");
        token.Browser.ShouldBe("Chrome");
        token.Os.ShouldBe("Windows");
        token.IpAddress.ShouldBe("203.0.113.10");
        token.UserAgentFingerprint.ShouldBe("FP");
        token.IsActive(Now).ShouldBeTrue();

        var replacement = RefreshToken.Issue(
            token.UserId,
            token.SessionId,
            "hash2",
            Now.AddMinutes(15),
            TimeSpan.FromDays(7),
            new DeviceMetadata(token.DeviceName, token.Browser, token.Os, token.IpAddress, token.UserAgentFingerprint)
        );
        token.Revoke(Now.AddMinutes(15), replacement.Id);

        token.IsRevoked.ShouldBeTrue();
        token.ReplacedByTokenId.ShouldBe(replacement.Id);
        replacement.SessionId.ShouldBe(token.SessionId);
    }

    [Fact]
    public void RefreshToken_without_device_has_no_metadata()
    {
        var token = RefreshToken.Issue(Guid.NewGuid(), Guid.CreateVersion7(), "hash", Now, TimeSpan.FromDays(7));

        token.DeviceName.ShouldBeNull();
        token.Browser.ShouldBeNull();
        token.Os.ShouldBeNull();
        token.IpAddress.ShouldBeNull();
        token.UserAgentFingerprint.ShouldBeNull();
    }

    [Fact]
    public void ApiKey_create_maps_scopes_and_lists_them_back()
    {
        var key = CoinBucket.Modules.Identity.Domain.ApiKeys.ApiKey.Create(
            Guid.NewGuid(),
            "Bot",
            "cbk_12345678901234567890123456789012",
            [1, 2, 3],
            CoinBucket.Modules.Identity.Domain.ApiKeys.ApiKeyScopes.Read | CoinBucket.Modules.Identity.Domain.ApiKeys.ApiKeyScopes.Trade,
            ["203.0.113.5"],
            Now
        );

        CoinBucket.Modules.Identity.Domain.ApiKeys.ApiKeyScopeNames.ToNames(key.Scopes).ShouldBe(["read", "trade"]);
        key.IsRevoked.ShouldBeFalse();
        key.ExpiresAt.ShouldBeNull();

        key.Revoke(Now.AddHours(1));
        key.IsRevoked.ShouldBeTrue();
    }

    [Theory]
    [InlineData(new string[] { }, "203.0.113.5", true)] // empty whitelist = any IP
    [InlineData(new[] { "203.0.113.5" }, "203.0.113.5", true)]
    [InlineData(new[] { "203.0.113.5" }, "198.51.100.7", false)]
    [InlineData(new[] { "203.0.113.5" }, null, false)]
    [InlineData(new[] { "127.0.0.1" }, "::ffff:127.0.0.1", true)]
    [InlineData(new[] { "203.0.113.0/24" }, "203.0.113.42", true)]
    public void ApiKey_ip_whitelist_matches_exact_addresses_and_cidr(string[] whitelist, string? remote, bool expected)
    {
        CoinBucket.Modules.Identity.Domain.ApiKeys.ApiKeyIpWhitelist.IsAllowed(whitelist, remote).ShouldBe(expected);
    }

    [Fact]
    public void LoginAttempt_truncates_long_user_agents_and_hashes_email()
    {
        var longUa = new string('a', 600);

        var attempt = LoginAttempt.Create(
            Guid.NewGuid(),
            " Alice@Example.com ",
            succeeded: false,
            LoginFailureReasons.InvalidPassword,
            LoginMethods.Password,
            "203.0.113.5",
            longUa,
            "Windows PC",
            "US",
            "NY",
            null,
            Now
        );

        attempt.UserAgent!.Length.ShouldBe(LoginAttempt.UserAgentMaxLength);
        attempt.Succeeded.ShouldBeFalse();
        attempt.FailureReason.ShouldBe(LoginFailureReasons.InvalidPassword);
        attempt.EmailHash.ShouldBe(LoginAttempt.HashEmail("alice@example.com"));
    }
}
