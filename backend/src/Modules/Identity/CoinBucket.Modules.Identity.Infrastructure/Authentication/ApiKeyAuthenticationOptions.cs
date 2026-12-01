using CoinBucket.BuildingBlocks.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authentication;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

internal sealed class ApiKeyAuthenticationOptions : AuthenticationSchemeOptions
{
    public const string SectionName = "Authentication:ApiKey";
    public int DefaultRecvWindowMilliseconds { get; set; } = ApiKeyDefaults.DefaultRecvWindowMilliseconds;
    public int MaxRecvWindowMilliseconds { get; set; } = ApiKeyDefaults.MaxRecvWindowMilliseconds;
}
