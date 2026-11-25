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

/// <summary>Issues an access token + a new refresh token for a user. Callers persist with the repository.</summary>
public sealed class AuthSessionFactory(
    ITokenService tokenService,
    IRefreshTokenRepository refreshTokens,
    TimeProvider timeProvider
)
{
    public (AuthResult Result, RefreshToken Token) Create(User user, DeviceMetadata? device = null) =>
        Create(user, device, null);

    /// <param name="authenticationMethods">
    /// Optional "amr" claim values (e.g. ["webauthn"]); null omits the claim, keeping tokens unchanged.
    /// </param>
    public (AuthResult Result, RefreshToken Token) Create(
        User user,
        DeviceMetadata? device,
        IReadOnlyList<string>? authenticationMethods
    )
    {
        var accessToken = authenticationMethods is null
            ? tokenService.CreateAccessToken(user)
            : tokenService.CreateAccessToken(user, authenticationMethods);
        var refreshValue = tokenService.CreateRefreshToken();
        var refreshToken = RefreshToken.Issue(
            user.Id,
            refreshValue.Hash,
            timeProvider.GetUtcNow(),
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
