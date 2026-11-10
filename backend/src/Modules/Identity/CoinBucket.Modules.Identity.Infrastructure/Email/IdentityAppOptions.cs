using System.ComponentModel.DataAnnotations;

namespace CoinBucket.Modules.Identity.Infrastructure.Email;

public sealed class IdentityAppOptions
{
    public const string SectionName = "App";

    [Required, Url]
    public string FrontendBaseUrl { get; init; } = string.Empty;
}
