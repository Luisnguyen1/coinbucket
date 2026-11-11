using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.UnitTests.Domain;

public class UserAgentInfoTests
{
    [Theory]
    [InlineData(
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36",
        "Windows PC",
        "Chrome",
        "Windows"
    )]
    [InlineData(
        "Mozilla/5.0 (iPhone; CPU iPhone OS 17_4 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.4 Mobile/15E148 Safari/604.1",
        "iPhone",
        "Safari",
        "iOS"
    )]
    [InlineData(
        "Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Mobile Safari/537.36",
        "Android device",
        "Chrome",
        "Android"
    )]
    [InlineData(
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Safari/605.1.15",
        "Mac",
        "Safari",
        "macOS"
    )]
    [InlineData(
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/126.0 Edg/126.0",
        "Windows PC",
        "Edge",
        "Windows"
    )]
    [InlineData("curl/8.6.0", "Unknown device", "curl", "Other")]
    public void Parse_labels_common_user_agents(string userAgent, string device, string browser, string os)
    {
        var info = UserAgentInfo.Parse(userAgent);

        info.DeviceName.ShouldBe(device);
        info.Browser.ShouldBe(browser);
        info.Os.ShouldBe(os);
    }

    [Fact]
    public void Parse_handles_missing_user_agent()
    {
        var info = UserAgentInfo.Parse(null);

        info.DeviceName.ShouldBe("Unknown device");
        info.Browser.ShouldBe("Unknown");
        info.Os.ShouldBe("Unknown");
    }

    [Fact]
    public void Fingerprint_is_stable_for_normalized_variants_and_null_for_empty()
    {
        var a = UserAgentInfo.Fingerprint("Mozilla/5.0 (Windows NT 10.0)  Chrome/126.0");
        var b = UserAgentInfo.Fingerprint("mozilla/5.0 (windows nt 10.0) chrome/126.0");
        var c = UserAgentInfo.Fingerprint("Mozilla/5.0 (iPhone; CPU iPhone OS 17_4) Safari/604.1");

        a.ShouldNotBeNull();
        b.ShouldNotBeNull();
        a.ShouldBe(b); // case and whitespace normalization
        a.ShouldNotBe(c); // different device is a different fingerprint
        UserAgentInfo.Fingerprint("   ").ShouldBeNull();
        UserAgentInfo.Fingerprint(null).ShouldBeNull();
    }
}
