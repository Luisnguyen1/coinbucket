using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Market.Application.Agent;

/// <summary>
/// A capability the market agent can invoke. Tools wrap existing use cases (queries/commands) so validation,
/// caching and authorization rules stay in one place.
/// </summary>
public interface IAgentTool
{
    /// <summary>Function name exposed to the model (snake_case).</summary>
    string Name { get; }

    /// <summary>What the tool does and when to use it, written for the model.</summary>
    string Description { get; }

    /// <summary>JSON-schema object describing the arguments.</summary>
    JsonElement Parameters { get; }

    /// <summary>Personal tools act on the signed-in user's data and are only offered to authenticated callers.</summary>
    bool RequiresUser { get; }

    /// <summary>True for tools that change the user's account (watchlist, alerts); these are capped per run.</summary>
    bool Mutates => false;

    /// <summary>Short human label shown in the UI while the tool runs ("Analyzing BTC (4h)").</summary>
    string Describe(AgentArgs args, string language);

    Task<AgentToolResult> ExecuteAsync(AgentArgs args, AgentToolContext context, CancellationToken cancellationToken);
}

/// <param name="UserId">The signed-in user, or null for anonymous visitors.</param>
public sealed record AgentToolContext(Guid? UserId, string Language, string DefaultInterval);

/// <param name="Content">Compact JSON (or text) handed back to the model.</param>
/// <param name="Summary">One-line, human-readable outcome for the UI.</param>
public sealed record AgentToolResult(
    bool Ok,
    string Content,
    string Summary,
    IReadOnlyList<AgentCoinCard>? Coins = null,
    AgentLink? Link = null,
    string? Mutated = null
)
{
    public static AgentToolResult Fail(string message) =>
        new(false, JsonSerializer.Serialize(new { error = message }, AgentJson.Options), message);

    public static AgentToolResult FromError(Error error) => Fail(error.Description);

    public static AgentToolResult Success(
        object payload,
        string summary,
        IReadOnlyList<AgentCoinCard>? coins = null,
        AgentLink? link = null,
        string? mutated = null
    ) => new(true, JsonSerializer.Serialize(payload, AgentJson.Options), summary, coins, link, mutated);
}

public static class AgentJson
{
    /// <summary>Compact camelCase JSON without nulls, to keep tool results token-cheap.</summary>
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    /// <summary>Parses a JSON-schema literal once (tools keep the result in a static field).</summary>
    public static JsonElement Schema(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }

    public static JsonElement EmptySchema { get; } = Schema("""{"type":"object","properties":{}}""");

    /// <summary>Rounds a price to 6 significant-ish decimals so tiny-cap coins keep precision.</summary>
    public static decimal? Price(decimal? value)
    {
        if (value is not { } v)
        {
            return null;
        }

        var abs = Math.Abs(v);
        var digits =
            abs >= 1000m ? 2
            : abs >= 1m ? 4
            : abs >= 0.01m ? 6
            : 10;
        return Math.Round(v, digits, MidpointRounding.AwayFromZero);
    }

    public static decimal? Round(decimal? value, int digits = 2) =>
        value is { } v ? Math.Round(v, digits, MidpointRounding.AwayFromZero) : null;

    /// <summary>Large amounts are rounded to whole units.</summary>
    public static decimal? Whole(decimal? value) =>
        value is { } v ? Math.Round(v, 0, MidpointRounding.AwayFromZero) : null;
}

/// <summary>
/// Lenient accessor over the model's JSON arguments. Free models often send numbers as strings or arrays as
/// comma-separated text, so every getter accepts both.
/// </summary>
public sealed class AgentArgs
{
    private readonly JsonElement _root;

    private AgentArgs(JsonElement root) => _root = root;

    public static AgentArgs Empty { get; } = new(JsonDocument.Parse("{}").RootElement.Clone());

    public static AgentArgs Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Empty;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object ? new AgentArgs(doc.RootElement.Clone()) : Empty;
        }
        catch (JsonException)
        {
            return Empty;
        }
    }

    public string? String(string name)
    {
        if (!_root.TryGetProperty(name, out var value))
        {
            return null;
        }

        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    public decimal? Decimal(string name)
    {
        if (!_root.TryGetProperty(name, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            var raw = value.GetString()?.Replace(",", string.Empty, StringComparison.Ordinal).Replace("$", "").Trim();
            if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
            {
                return parsed;
            }
        }

        return null;
    }

    public int? Int(string name) => Decimal(name) is { } d ? (int)Math.Round(d) : null;

    public IReadOnlyList<string> StringList(string name)
    {
        if (!_root.TryGetProperty(name, out var value))
        {
            return [];
        }

        IEnumerable<string?> raw = value.ValueKind switch
        {
            JsonValueKind.Array => value
                .EnumerateArray()
                .Select(e => e.ValueKind == JsonValueKind.String ? e.GetString() : e.GetRawText()),
            JsonValueKind.String => (value.GetString() ?? string.Empty).Split(','),
            _ => [],
        };

        return raw.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()).ToList();
    }

    /// <summary>Arguments as a flat dictionary for the UI (tool_start event).</summary>
    public IReadOnlyDictionary<string, object?> ToDictionary()
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var property in _root.EnumerateObject())
        {
            result[property.Name] = property.Value.ValueKind switch
            {
                JsonValueKind.String => property.Value.GetString(),
                JsonValueKind.Number => property.Value.TryGetDecimal(out var d) ? d : property.Value.GetRawText(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Array => string.Join(
                    ", ",
                    property
                        .Value.EnumerateArray()
                        .Select(e => e.ValueKind == JsonValueKind.String ? e.GetString() : e.GetRawText())
                ),
                JsonValueKind.Null => null,
                _ => property.Value.GetRawText(),
            };
        }

        return result;
    }
}
