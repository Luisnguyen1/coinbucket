using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>Audience of the short-lived two-factor sign-in ticket; distinct from the access-token audience so a ticket can never be replayed as a full access token.</summary>
    public const string TwoFactorAudienceSuffix = "-2fa";

    [Required]
    public string Issuer { get; init; } = "coinbucket";

    [Required]
    public string Audience { get; init; } = "coinbucket-web";

    /// <summary>HMAC-SHA256 key, at least 32 characters. Never commit a production key: use user-secrets / env vars / a vault.</summary>
    [Required, MinLength(32)]
    public string SigningKey { get; init; } = string.Empty;

    [Range(1, 60)]
    public int AccessTokenMinutes { get; init; } = 15;

    [Range(1, 90)]
    public int RefreshTokenDays { get; init; } = 7;

    [Range(1, 30)]
    public int TwoFactorTicketMinutes { get; init; } = 5;

    public string TwoFactorAudience => Audience + TwoFactorAudienceSuffix;

    public SymmetricSecurityKey GetSecurityKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}

internal sealed class JwtTokenService(IOptions<JwtOptions> options, TimeProvider timeProvider) : ITokenService
{
    private readonly JwtOptions _options = options.Value;
    private readonly JsonWebTokenHandler _handler = new();

    public TimeSpan RefreshTokenLifetime => TimeSpan.FromDays(_options.RefreshTokenDays);

    public TimeSpan TwoFactorTicketLifetime => TimeSpan.FromMinutes(_options.TwoFactorTicketMinutes);

    public AccessToken CreateAccessToken(User user) => CreateAccessToken(user, null);

    public AccessToken CreateAccessToken(User user, IReadOnlyList<string>? authenticationMethods)
    {
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddMinutes(_options.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email!),
            new(JwtRegisteredClaimNames.Name, user.DisplayName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        // RFC 8176 authentication method references, e.g. "pwd" / "otp" / "webauthn".
        claims.AddRange(authenticationMethods?.Select(method => new Claim("amr", method)) ?? []);

        var token = _handler.CreateToken(
            new SecurityTokenDescriptor
            {
                Issuer = _options.Issuer,
                Audience = _options.Audience,
                IssuedAt = now.UtcDateTime,
                NotBefore = now.UtcDateTime,
                Expires = expiresAt.UtcDateTime,
                SigningCredentials = new SigningCredentials(_options.GetSecurityKey(), SecurityAlgorithms.HmacSha256),
                Subject = new ClaimsIdentity(claims),
            }
        );

        return new AccessToken(token, expiresAt);
    }

    public AccessToken CreateTwoFactorTicket(User user)
    {
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.Add(TwoFactorTicketLifetime);

        var token = _handler.CreateToken(
            new SecurityTokenDescriptor
            {
                Issuer = _options.Issuer,
                Audience = _options.TwoFactorAudience,
                IssuedAt = now.UtcDateTime,
                NotBefore = now.UtcDateTime,
                Expires = expiresAt.UtcDateTime,
                SigningCredentials = new SigningCredentials(_options.GetSecurityKey(), SecurityAlgorithms.HmacSha256),
                Subject = new ClaimsIdentity([
                    new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                    new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
                    // Marks step 1 (password) as passed; the account still owes a second factor.
                    new Claim("amr", "pwd"),
                ]),
            }
        );

        return new AccessToken(token, expiresAt);
    }

    public async Task<Guid?> ValidateTwoFactorTicketAsync(string ticket)
    {
        if (string.IsNullOrWhiteSpace(ticket))
        {
            return null;
        }

        var result = await _handler.ValidateTokenAsync(
            ticket,
            new TokenValidationParameters
            {
                ValidIssuer = _options.Issuer,
                ValidAudience = _options.TwoFactorAudience,
                IssuerSigningKey = _options.GetSecurityKey(),
                ValidateIssuerSigningKey = true,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30),
            }
        );

        if (!result.IsValid)
        {
            return null;
        }

        var sub = result.Claims.FirstOrDefault(c => c.Key == JwtRegisteredClaimNames.Sub).Value as string;
        return Guid.TryParse(sub, out var userId) ? userId : null;
    }

    public RefreshTokenValue CreateRefreshToken()
    {
        var raw = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));
        return new RefreshTokenValue(raw, HashRefreshToken(raw));
    }

    public string HashRefreshToken(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}
