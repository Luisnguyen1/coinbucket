using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Auth;

/// <summary>The signed-in user as returned by register/login/refresh/me. EmailConfirmed lets the frontend nudge unverified users (ACC-003).</summary>
public sealed record UserDto(Guid Id, string Email, string DisplayName, bool EmailConfirmed)
{
    public static UserDto From(User user) => new(user.Id, user.Email!, user.DisplayName, user.EmailConfirmed);
}

/// <summary>Result of a successful sign-in or refresh. The refresh token is delivered as an httpOnly cookie, never in the body.</summary>
public sealed record AuthResult(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserDto User
);

/// <summary>Issues an access token + a new refresh token for a user. Callers persist with the repository.</summary>
public sealed class AuthSessionFactory(
    ITokenService tokenService,
    IRefreshTokenRepository refreshTokens,
    TimeProvider timeProvider
)
{
    public (AuthResult Result, RefreshToken Token) Create(User user)
    {
        var accessToken = tokenService.CreateAccessToken(user);
        var refreshValue = tokenService.CreateRefreshToken();
        var refreshToken = RefreshToken.Issue(
            user.Id,
            refreshValue.Hash,
            timeProvider.GetUtcNow(),
            tokenService.RefreshTokenLifetime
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
