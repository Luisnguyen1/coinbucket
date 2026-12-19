using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CoinBucket.Modules.Market.Application.Abstractions;

namespace CoinBucket.Modules.Market.Application.Agent;

/// <summary>
/// Some (mostly small, free) models ignore the function-calling API and write tool calls into the answer as text,
/// e.g. <c>&lt;tool_call&gt;screen_coins()&lt;/tool_call&gt;</c> or <c>&lt;function=x&gt;{...}&lt;/function&gt;</c>.
/// This filter sits on the streamed answer: it passes prose through, holds back text that might be the start of such
/// markup, and swallows everything from the first confirmed marker to the end of the turn. The swallowed text can be
/// turned back into real tool calls with <see cref="TryParseToolCalls"/>.
/// </summary>
internal sealed partial class ToolMarkupFilter
{
    // Openers seen in the wild (Hermes/Qwen, Llama, Mistral, Gemma, DeepSeek, Nemotron and XML-style templates).
    private static readonly string[] Markers =
    [
        "<tool_call",
        "</tool_call",
        "<tool_code",
        "<tool_use",
        "<toolcall",
        "<function=",
        "<function_call",
        "<functioncall",
        "</function",
        "<invoke",
        "<parameter",
        "<arg_key",
        "<arg_value",
        "</arg_value",
        "<|tool",
        "<|python_tag|>",
        "<|start_header_id|>",
        "<|im_start|>",
        "<｜tool",
        "[tool_calls]",
        "[tool_request]",
    ];

    private readonly StringBuilder _pending = new();
    private readonly StringBuilder _swallowed = new();

    /// <summary>True once markup was detected; everything after it was withheld.</summary>
    public bool SawMarkup { get; private set; }

    /// <summary>The withheld markup (and anything after it).</summary>
    public string Swallowed => _swallowed.ToString();

    /// <summary>Feed one streamed chunk; returns the text that is safe to show now.</summary>
    public string Push(string chunk)
    {
        if (SawMarkup)
        {
            _swallowed.Append(chunk);
            return string.Empty;
        }

        _pending.Append(chunk);
        var text = _pending.ToString();
        _pending.Clear();

        var output = new StringBuilder(text.Length);
        var i = 0;
        while (i < text.Length)
        {
            var next = text.IndexOfAny(['<', '['], i);
            if (next < 0)
            {
                output.Append(text, i, text.Length - i);
                break;
            }

            output.Append(text, i, next - i);
            switch (Match(text.AsSpan(next)))
            {
                case MarkerMatch.Full:
                    SawMarkup = true;
                    _swallowed.Append(text, next, text.Length - next);
                    return output.ToString();
                case MarkerMatch.Partial:
                    // Could still become a marker: hold it until the next chunk decides.
                    _pending.Append(text, next, text.Length - next);
                    return output.ToString();
                default:
                    output.Append(text[next]);
                    i = next + 1;
                    break;
            }
        }

        return output.ToString();
    }

    /// <summary>End of the turn: releases held-back text that never became markup.</summary>
    public string Flush()
    {
        if (SawMarkup)
        {
            return string.Empty;
        }

        var rest = _pending.ToString();
        _pending.Clear();
        return rest;
    }

    /// <summary>Removes tool-call markup from a finished text (e.g. an earlier answer sent back as history).</summary>
    public static string Strip(string text)
    {
        var filter = new ToolMarkupFilter();
        return (filter.Push(text) + filter.Flush()).TrimEnd();
    }

    private enum MarkerMatch
    {
        None,
        Partial,
        Full,
    }

    private static MarkerMatch Match(ReadOnlySpan<char> rest)
    {
        var partial = false;
        foreach (var marker in Markers)
        {
            if (rest.Length >= marker.Length)
            {
                if (rest[..marker.Length].Equals(marker, StringComparison.OrdinalIgnoreCase))
                {
                    return MarkerMatch.Full;
                }
            }
            else if (marker.AsSpan(0, rest.Length).Equals(rest, StringComparison.OrdinalIgnoreCase))
            {
                partial = true;
            }
        }

        return partial ? MarkerMatch.Partial : MarkerMatch.None;
    }

    /// <summary>
    /// Recovers tool calls from swallowed markup when they name tools the agent offers. Understands JSON payloads
    /// (<c>{"name":..,"arguments":{..}}</c>), <c>&lt;function=name&gt;{..}</c> and call syntax (<c>name(k="v")</c>).
    /// </summary>
    public static bool TryParseToolCalls(
        string markup,
        IReadOnlySet<string> toolNames,
        int step,
        out List<LlmToolCall> calls
    )
    {
        var found = new List<LlmToolCall>();
        calls = found;
        if (string.IsNullOrWhiteSpace(markup))
        {
            return false;
        }

        void Add(string name, string? argumentsJson)
        {
            name = name.Trim();
            if (!toolNames.Contains(name) || found.Count >= MarketAgent.MaxToolCallsPerStep)
            {
                return;
            }

            found.Add(new LlmToolCall($"text_{step}_{found.Count}", name, NormalizeArguments(argumentsJson)));
        }

        // 1. JSON objects carrying a tool name: Hermes/Qwen <tool_call>{...}</tool_call>, [TOOL_CALLS][{...}].
        foreach (Match m in JsonObjectRegex().Matches(markup))
        {
            if (TryReadNamedCall(m.Value, out var name, out var args))
            {
                Add(name, args);
            }
        }

        if (calls.Count > 0)
        {
            return true;
        }

        // 2. <function=name>{json}</function> / <function=name>.
        foreach (Match m in FunctionTagRegex().Matches(markup))
        {
            Add(m.Groups["name"].Value, m.Groups["args"].Success ? m.Groups["args"].Value : null);
        }

        if (calls.Count > 0)
        {
            return true;
        }

        // 3. Call syntax: name(), name({...}), name(key="v", n=3).
        foreach (Match m in CallSyntaxRegex().Matches(markup))
        {
            Add(m.Groups["name"].Value, KeyValuesToJson(m.Groups["args"].Value));
        }

        return calls.Count > 0;
    }

    private static bool TryReadNamedCall(string json, out string name, out string? arguments)
    {
        name = string.Empty;
        arguments = null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            if (root.TryGetProperty("function", out var fn) && fn.ValueKind == JsonValueKind.Object)
            {
                root = fn;
            }

            if (!root.TryGetProperty("name", out var n) || n.ValueKind != JsonValueKind.String)
            {
                return false;
            }

            name = n.GetString() ?? string.Empty;
            foreach (var key in (string[])["arguments", "parameters", "args", "input"])
            {
                if (root.TryGetProperty(key, out var a))
                {
                    arguments = a.ValueKind == JsonValueKind.String ? a.GetString() : a.GetRawText();
                    break;
                }
            }

            return name.Length > 0;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? KeyValuesToJson(string args)
    {
        args = args.Trim();
        if (args.Length == 0)
        {
            return null;
        }

        if (args.StartsWith('{'))
        {
            return args;
        }

        var obj = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (Match kv in KeyValueRegex().Matches(args))
        {
            var raw = kv.Groups["value"].Value.Trim();
            obj[kv.Groups["key"].Value] =
                raw.Length >= 2 && (raw[0] == '"' || raw[0] == '\'') ? raw[1..^1]
                : decimal.TryParse(
                    raw,
                    System.Globalization.NumberStyles.Number,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out var number
                )
                    ? number
                : bool.TryParse(raw, out var flag) ? flag
                : raw;
        }

        return obj.Count == 0 ? null : JsonSerializer.Serialize(obj);
    }

    private static string NormalizeArguments(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return "{}";
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object ? doc.RootElement.GetRawText() : "{}";
        }
        catch (JsonException)
        {
            return "{}";
        }
    }

    // Balanced enough for one level of nested "arguments":{...}; deeper payloads fall through to the other forms.
    [GeneratedRegex("""\{(?:[^{}]|\{(?:[^{}]|\{[^{}]*\})*\})*\}""", RegexOptions.None, 200)]
    private static partial Regex JsonObjectRegex();

    [GeneratedRegex("""<function=(?<name>[a-z_][a-z0-9_]*)>\s*(?<args>\{[\s\S]*?\})?""", RegexOptions.IgnoreCase, 200)]
    private static partial Regex FunctionTagRegex();

    [GeneratedRegex("""(?<![a-z0-9_])(?<name>[a-z_][a-z0-9_]*)\s*\((?<args>[^()]*)\)""", RegexOptions.None, 200)]
    private static partial Regex CallSyntaxRegex();

    [GeneratedRegex(
        """(?<key>[a-zA-Z_][a-zA-Z0-9_]*)\s*[=:]\s*(?<value>"[^"]*"|'[^']*'|[^,\s]+)""",
        RegexOptions.None,
        200
    )]
    private static partial Regex KeyValueRegex();
}
