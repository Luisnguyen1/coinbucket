using CoinBucket.Modules.Identity.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Identity.Infrastructure.Email;

internal sealed class IdentityLinkBuilder(IOptions<IdentityAppOptions> options) : IIdentityLinkBuilder
{
    private readonly string _baseUrl = options.Value.FrontendBaseUrl.TrimEnd('/');

    public string EmailVerification(Guid userId, string token) =>
        $"{_baseUrl}/verify-email?userId={Uri.EscapeDataString(userId.ToString())}&token={Uri.EscapeDataString(token)}";

    public string PasswordReset(Guid userId, string token) =>
        $"{_baseUrl}/reset-password?uid={Uri.EscapeDataString(userId.ToString())}&token={Uri.EscapeDataString(token)}";

    public string Login() => $"{_baseUrl}/login";
}
