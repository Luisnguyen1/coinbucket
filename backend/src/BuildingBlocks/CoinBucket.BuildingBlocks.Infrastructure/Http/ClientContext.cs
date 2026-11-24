using CoinBucket.BuildingBlocks.Application.Abstractions;
using Microsoft.AspNetCore.Http;

namespace CoinBucket.BuildingBlocks.Infrastructure.Http;

internal sealed class ClientContext(IHttpContextAccessor httpContextAccessor) : IClientContext
{
    private const int MaxUserAgentLength = 512;

    public string? IpAddress => httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent
    {
        get
        {
            var value = httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString();
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return value.Length <= MaxUserAgentLength ? value : value[..MaxUserAgentLength];
        }
    }
}
