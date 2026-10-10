using System.Security.Claims;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using Microsoft.AspNetCore.Http;

namespace CoinBucket.BuildingBlocks.Infrastructure.Authentication;

internal sealed class UserContext(IHttpContextAccessor httpContextAccessor) : IUserContext
{
    public bool IsAuthenticated => httpContextAccessor.HttpContext?.User.Identity?.IsAuthenticated ?? false;

    public Guid UserId =>
        httpContextAccessor.HttpContext?.User.GetUserId()
        ?? throw new InvalidOperationException("The current request is not authenticated.");
}

public static class ClaimsPrincipalExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? principal.FindFirstValue("sub");
        return Guid.TryParse(value, out var id) ? id : null;
    }
}
