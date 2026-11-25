using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Auth;

/// <summary>The signed-in user as returned by register/login/refresh/me. EmailConfirmed lets the frontend nudge unverified users (ACC-003).</summary>
public sealed record UserDto(Guid Id, string Email, string DisplayName, bool EmailConfirmed, bool TwoFactorEnabled)
{
    public static UserDto From(User user) =>
        new(user.Id, user.Email!, user.DisplayName, user.EmailConfirmed, user.TwoFactorEnabled);
}

/// <summary>Result of a successful sign-in or refresh. The refresh token is delivered as an httpOnly cookie, never in the body.</summary>
public sealed record AuthResult(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserDto User
);

/// <summary>
/// Issued instead of a session when the account has 2FA enabled: an opaque challenge for the second
/// step plus the methods the account can use to complete it ("totp", "recovery_code", "passkey").
/// </summary>
public sealed record TwoFactorChallenge(string ChallengeToken, DateTimeOffset ExpiresAt, IReadOnlyList<string> Methods);

/// <summary>The outcome of step 1 of sign-in: either a full session, or a 2FA challenge.</summary>
public sealed record LoginOutcome
{
    public AuthResult? Session { get; }

    public TwoFactorChallenge? TwoFactor { get; }

    private LoginOutcome(AuthResult? session, TwoFactorChallenge? twoFactor)
    {
        Session = session;
        TwoFactor = twoFactor;
    }

    public static LoginOutcome Complete(AuthResult session) => new(session, null);

    public static LoginOutcome Challenge(TwoFactorChallenge challenge) => new(null, challenge);
}

/// <summary>
/// Issues an access token + a new refresh token for a user. A new sign-in creates a session from the
/// current client context; a refresh reuses <c>sessionId</c> and touches that session (SEC-002).
/// Callers persist with the repositories (both share the module DbContext, so one SaveChanges covers both).
/// </summary>
public sealed class AuthSessionFactory(
    ITokenService tokenService,
    IRefreshTokenRepository refreshTokens,
    IUserSessionRepository userSessions,
    IClientContext clientContext,
    IUserAgentParser userAgentParser,
    IGeoIpLocator geoIpLocator,
    TimeProvider timeProvider
)
{
    public Task<(AuthResult Result, RefreshToken Token)> Create(
        User user,
        DeviceMetadata? device = null,
        CancellationToken cancellationToken = default
    ) => CreateCore(user, device, null, null, cancellationToken);

    /// <param name="authenticationMethods">
    /// Optional "amr" claim values (e.g. ["webauthn"]); null omits the claim, keeping tokens unchanged.
    /// </param>
    public Task<(AuthResult Result, RefreshToken Token)> Create(
        User user,
        DeviceMetadata? device,
        IReadOnlyList<string>? authenticationMethods,
        CancellationToken cancellationToken = default
    ) => CreateCore(user, device, null, authenticationMethods, cancellationToken);

    /// <summary>Refreshes inside an existing session: reuses and touches it instead of creating a new one.</summary>
    public Task<(AuthResult Result, RefreshToken Token)> Create(
        User user,
        DeviceMetadata? device,
        Guid? sessionId,
        IReadOnlyList<string>? authenticationMethods = null,
        CancellationToken cancellationToken = default
    ) => CreateCore(user, device, sessionId, authenticationMethods, cancellationToken);

    private async Task<(AuthResult Result, RefreshToken Token)> CreateCore(
        User user,
        DeviceMetadata? device,
        Guid? sessionId,
        IReadOnlyList<string>? authenticationMethods,
        CancellationToken cancellationToken
    )
    {
        var now = timeProvider.GetUtcNow();
        var ip = clientContext.IpAddress;
        Guid activeSessionId;

        if (sessionId.HasValue)
        {
            // Refresh keeps the session identity and records this use; only the token rotates.
            var current = await userSessions.GetAsync(sessionId.Value, cancellationToken);
            if (current is null || current.UserId != user.Id)
            {
                throw new InvalidOperationException($"Session {sessionId} is not available for this user.");
            }

            current.Touch(now, ip);
            activeSessionId = current.Id;
        }
        else
        {
            var agent = userAgentParser.Parse(clientContext.UserAgent);
            var location = geoIpLocator.Locate(ip);
            var session = UserSession.Start(
                user.Id,
                now,
                ip,
                clientContext.UserAgent,
                agent.DeviceName,
                agent.DeviceType,
                location?.Country,
                location?.City
            );
            userSessions.Add(session);
            activeSessionId = session.Id;
        }

        var accessToken = authenticationMethods is null
            ? tokenService.CreateAccessToken(user, activeSessionId)
            : tokenService.CreateAccessToken(user, activeSessionId, authenticationMethods);
        var refreshValue = tokenService.CreateRefreshToken();
        var refreshToken = RefreshToken.Issue(
            user.Id,
            activeSessionId,
            refreshValue.Hash,
            now,
            tokenService.RefreshTokenLifetime,
            device
        );

        refreshTokens.Add(refreshToken);

        var result = new AuthResult(
            accessToken.Token,
            accessToken.ExpiresAt,
            refreshValue.Raw,
            refreshToken.ExpiresAt,
            UserDto.From(user)
        );

        return (result, refreshToken);
    }
}
