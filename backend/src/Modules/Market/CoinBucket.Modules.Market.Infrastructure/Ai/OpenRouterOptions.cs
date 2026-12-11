using System.ComponentModel.DataAnnotations;

namespace CoinBucket.Modules.Market.Infrastructure.Ai;

public sealed class OpenRouterOptions
{
    public const string SectionName = "OpenRouter";

    [Required, Url]
    public string BaseUrl { get; init; } = "https://openrouter.ai/api/v1";

    public string ApiKey { get; init; } = string.Empty;

    public string DefaultModel { get; init; } = "openrouter/free";

    public string[] FallbackModels { get; init; } =
    [
        "google/gemma-4-31b-it:free",
        "google/gemma-4-26b-a4b-it:free",
        "openrouter/free",
        "nvidia/nemotron-3.5-lightning:free",
        "nvidia/nemotron-3-nano-omni-30b-a3b-reasoning:free",
    ];

    [Range(5, 180)]
    public int TimeoutSeconds { get; init; } = 45;
}
