namespace CoinBucket.Modules.Identity.Domain.ApiKeys;

[Flags]
public enum ApiKeyScopes
{
    Read = 1,
    Trade = 2,
    Withdraw = 4,
}

public static class ApiKeyScopeNames
{
    public static readonly string[] All = ["read", "trade", "withdraw"];

    public static bool TryParse(IEnumerable<string>? names, out ApiKeyScopes scopes)
    {
        scopes = ApiKeyScopes.Read;
        if (names is null)
        {
            return true;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in names)
        {
            var name = raw.Trim().ToLowerInvariant();
            if (name.Length == 0 || !seen.Add(name))
            {
                scopes = default;
                return false;
            }

            switch (name)
            {
                case "read":
                    scopes |= ApiKeyScopes.Read;
                    break;
                case "trade":
                    scopes |= ApiKeyScopes.Trade;
                    break;
                case "withdraw":
                    scopes |= ApiKeyScopes.Withdraw;
                    break;
                default:
                    scopes = default;
                    return false;
            }
        }

        return scopes.HasFlag(ApiKeyScopes.Read);
    }

    public static IReadOnlyList<string> ToNames(this ApiKeyScopes scopes)
    {
        var names = new List<string>(3);
        if (scopes.HasFlag(ApiKeyScopes.Read))
        {
            names.Add("read");
        }

        if (scopes.HasFlag(ApiKeyScopes.Trade))
        {
            names.Add("trade");
        }

        if (scopes.HasFlag(ApiKeyScopes.Withdraw))
        {
            names.Add("withdraw");
        }

        return names;
    }
}
