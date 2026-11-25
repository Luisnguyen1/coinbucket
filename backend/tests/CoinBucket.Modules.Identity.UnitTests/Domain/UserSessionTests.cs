using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.UnitTests.Domain;

public class UserSessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 25, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Start_captures_device_ip_location_and_initial_last_seen()
    {
        var userId = Guid.CreateVersion7();
        var session = UserSession.Start(
            userId,
            Now,
            "203.0.113.10",
            "Mozilla/5.0 Chrome/141.0",
            "Chrome 141 on Windows",
            DeviceType.Desktop,
            "vn",
            "Ho Chi Minh City"
        );

        session.Id.ShouldNotBe(Guid.Empty);
        session.UserId.ShouldBe(userId);
        session.CreatedAt.ShouldBe(Now);
        session.LastSeenAt.ShouldBe(Now);
        session.IpAddress.ShouldBe("203.0.113.10");
        session.UserAgent.ShouldBe("Mozilla/5.0 Chrome/141.0");
        session.DeviceName.ShouldBe("Chrome 141 on Windows");
        session.DeviceType.ShouldBe(DeviceType.Desktop);
        session.Country.ShouldBe("VN");
        session.City.ShouldBe("Ho Chi Minh City");
        session.IsRevoked.ShouldBeFalse();
    }

    [Fact]
    public void Start_truncates_fields_to_column_lengths()
    {
        var session = UserSession.Start(
            Guid.NewGuid(),
            Now,
            new string('1', 60),
            new string('a', 600),
            new string('d', 300),
            DeviceType.Mobile,
            "VNM",
            new string('c', 120)
        );

        session.IpAddress!.Length.ShouldBe(UserSession.IpAddressMaxLength);
        session.UserAgent!.Length.ShouldBe(UserSession.UserAgentMaxLength);
        session.DeviceName!.Length.ShouldBe(UserSession.DeviceNameMaxLength);
        session.Country!.Length.ShouldBe(UserSession.CountryMaxLength);
        session.City!.Length.ShouldBe(UserSession.CityMaxLength);
    }

    [Fact]
    public void Touch_updates_last_seen_and_ip_but_keeps_ip_when_blank()
    {
        var session = UserSession.Start(
            Guid.NewGuid(),
            Now,
            "203.0.113.10",
            null,
            null,
            DeviceType.Unknown,
            null,
            null
        );

        session.Touch(Now.AddMinutes(10), "198.51.100.7");
        session.LastSeenAt.ShouldBe(Now.AddMinutes(10));
        session.IpAddress.ShouldBe("198.51.100.7");

        session.Touch(Now.AddMinutes(20), "  ");
        session.LastSeenAt.ShouldBe(Now.AddMinutes(20));
        session.IpAddress.ShouldBe("198.51.100.7");
    }

    [Theory]
    [InlineData(RevokedReason.Logout)]
    [InlineData(RevokedReason.UserRevoked)]
    [InlineData(RevokedReason.RevokeAll)]
    [InlineData(RevokedReason.PasswordReset)]
    [InlineData(RevokedReason.TokenReuse)]
    public void Revoke_stamps_time_and_reason_once(RevokedReason reason)
    {
        var session = UserSession.Start(Guid.NewGuid(), Now, null, null, null, DeviceType.Tablet, null, null);

        session.Revoke(Now.AddHours(1), reason);

        session.IsRevoked.ShouldBeTrue();
        session.RevokedAt.ShouldBe(Now.AddHours(1));
        session.RevokedReason.ShouldBe(reason);

        session.Revoke(Now.AddHours(2), RevokedReason.TokenReuse);
        session.RevokedAt.ShouldBe(Now.AddHours(1));
        session.RevokedReason.ShouldBe(reason);
    }
}
