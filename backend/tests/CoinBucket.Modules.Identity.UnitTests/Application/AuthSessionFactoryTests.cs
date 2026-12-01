using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Auth;
using CoinBucket.Modules.Identity.Domain.Users;
using NSubstitute;

namespace CoinBucket.Modules.Identity.UnitTests.Application;

public class AuthSessionFactoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Create_new_login_starts_session_from_client_context()
    {
        var user = User.Create("alice@example.com", "Alice", Now);
        var tokens = Substitute.For<IRefreshTokenRepository>();
        var sessions = Substitute.For<IUserSessionRepository>();
        var client = Substitute.For<IClientContext>();
        client.IpAddress.Returns("203.0.113.10");
        client.UserAgent.Returns("Mozilla/5.0 Chrome/141.0 on Windows");

        var agentParser = Substitute.For<IUserAgentParser>();
        agentParser
            .Parse(Arg.Any<string?>())
            .Returns(new UserAgentDetails("Chrome 141 on Windows", DeviceType.Desktop));
        var geo = Substitute.For<IGeoIpLocator>();
        geo.Locate(Arg.Any<string?>()).Returns(new GeoIpLocation("US", "Seattle"));

        var tokenService = Substitute.For<ITokenService>();
        tokenService.RefreshTokenLifetime.Returns(TimeSpan.FromDays(7));
        tokenService.CreateRefreshToken().Returns(new RefreshTokenValue("raw", "hash"));
        tokenService.CreateAccessToken(user, Arg.Any<Guid>()).Returns(new AccessToken("jwt", Now.AddMinutes(15)));

        var time = Substitute.For<TimeProvider>();
        time.GetUtcNow().Returns(Now);

        var factory = new AuthSessionFactory(tokenService, tokens, sessions, client, agentParser, geo, time);

        var (result, refreshToken) = await factory.Create(
            user,
            cancellationToken: TestContext.Current.CancellationToken
        );

        var added =
            sessions
                .ReceivedCalls()
                .Single(call => call.GetMethodInfo().Name == nameof(IUserSessionRepository.Add))
                .GetArguments()
                .Single() as UserSession;
        added.ShouldNotBeNull();
        added.UserId.ShouldBe(user.Id);
        added.IpAddress.ShouldBe("203.0.113.10");
        added.UserAgent.ShouldBe("Mozilla/5.0 Chrome/141.0 on Windows");
        added.DeviceName.ShouldBe("Chrome 141 on Windows");
        added.DeviceType.ShouldBe(DeviceType.Desktop);
        added.Country.ShouldBe("US");
        added.City.ShouldBe("Seattle");
        added.CreatedAt.ShouldBe(Now);
        refreshToken.SessionId.ShouldBe(added.Id);
        result.AccessToken.ShouldBe("jwt");
        tokenService.Received().CreateAccessToken(user, added.Id);
        tokens.Received().Add(refreshToken);
    }

    [Fact]
    public async Task Create_refresh_reuses_session_id_and_touches_session()
    {
        var user = User.Create("alice@example.com", "Alice", Now);
        var existing = UserSession.Start(
            user.Id,
            Now.AddDays(-1),
            "203.0.113.10",
            "old-agent",
            "Chrome 141 on Windows",
            DeviceType.Desktop,
            "US",
            "Seattle"
        );

        var tokens = Substitute.For<IRefreshTokenRepository>();
        var sessions = Substitute.For<IUserSessionRepository>();
        sessions.GetAsync(existing.Id, Arg.Any<CancellationToken>()).Returns(existing);

        var client = Substitute.For<IClientContext>();
        client.IpAddress.Returns("198.51.100.7");
        client.UserAgent.Returns("new-agent");

        var agentParser = Substitute.For<IUserAgentParser>();
        var geo = Substitute.For<IGeoIpLocator>();

        var tokenService = Substitute.For<ITokenService>();
        tokenService.RefreshTokenLifetime.Returns(TimeSpan.FromDays(7));
        tokenService.CreateRefreshToken().Returns(new RefreshTokenValue("raw2", "hash2"));
        tokenService.CreateAccessToken(user, Arg.Any<Guid>()).Returns(new AccessToken("jwt2", Now.AddMinutes(15)));

        var time = Substitute.For<TimeProvider>();
        time.GetUtcNow().Returns(Now);

        var factory = new AuthSessionFactory(tokenService, tokens, sessions, client, agentParser, geo, time);

        var (_, refreshToken) = await factory.Create(
            user,
            null,
            existing.Id,
            null,
            TestContext.Current.CancellationToken
        );

        refreshToken.SessionId.ShouldBe(existing.Id);
        existing.LastSeenAt.ShouldBe(Now);
        existing.IpAddress.ShouldBe("198.51.100.7");
        existing.UserAgent.ShouldBe("old-agent"); // sign-in metadata stays stable across rotation
        sessions.DidNotReceive().Add(Arg.Any<UserSession>());
        tokenService.Received().CreateAccessToken(user, existing.Id);
        agentParser.DidNotReceive().Parse(Arg.Any<string?>());
        geo.DidNotReceive().Locate(Arg.Any<string?>());
    }
}
