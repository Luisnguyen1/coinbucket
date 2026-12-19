namespace CoinBucket.Api.Extensions;

internal static class DotEnvConfiguration
{
    private static readonly string[] ApiKeyNames = ["OPENROUTER_API_KEY", "OPENROUTER_TOKEN", "API_TOKEN"];

    /// <summary>
    /// Reads a local <c>.env</c> file (searching from current/base directories up to the repository root)
    /// and maps the OpenRouter key (<c>OPENROUTER_API_KEY</c>, <c>OPENROUTER_TOKEN</c> or <c>API_TOKEN</c>, any case) and
    /// <c>BASE_URL</c> to the <c>OpenRouter</c> configuration section.
    /// Existing non-empty <c>OpenRouter:ApiKey</c> values (e.g. from <c>OpenRouter__ApiKey</c> or user-secrets) take precedence.
    /// </summary>
    public static IConfigurationBuilder AddDotEnvOpenRouterFallback(this ConfigurationManager configuration)
    {
        var envFile = FindDotEnvFile(Directory.GetCurrentDirectory()) ?? FindDotEnvFile(AppContext.BaseDirectory);
        if (envFile is null)
        {
            return configuration;
        }

        var values = ParseDotEnv(envFile);
        var overrides = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        var apiToken = ApiKeyNames
            .Select(name => values.TryGetValue(name, out var value) ? value : null)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
        if (string.IsNullOrWhiteSpace(configuration["OpenRouter:ApiKey"]) && apiToken is not null)
        {
            overrides["OpenRouter:ApiKey"] = apiToken;
        }

        if (values.TryGetValue("BASE_URL", out var baseUrl) && !string.IsNullOrWhiteSpace(baseUrl))
        {
            overrides["OpenRouter:BaseUrl"] = baseUrl;
        }

        if (overrides.Count > 0)
        {
            configuration.AddInMemoryCollection(overrides);
        }

        return configuration;
    }

    private static string? FindDotEnvFile(string startDirectory)
    {
        var dir = new DirectoryInfo(startDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, ".env");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            if (Directory.Exists(Path.Combine(dir.FullName, ".git")))
            {
                break;
            }

            dir = dir.Parent;
        }

        return null;
    }

    private static Dictionary<string, string> ParseDotEnv(string path)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (line.StartsWith("export ", StringComparison.Ordinal))
            {
                line = line["export ".Length..].TrimStart();
            }

            var separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim();

            if (
                value.Length >= 2
                && ((value.StartsWith('"') && value.EndsWith('"')) || (value.StartsWith('\'') && value.EndsWith('\'')))
            )
            {
                value = value[1..^1];
            }

            if (key.Length > 0)
            {
                result[key] = value;
            }
        }

        return result;
    }
}
