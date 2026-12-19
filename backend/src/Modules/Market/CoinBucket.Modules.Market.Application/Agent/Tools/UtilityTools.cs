using System.Text.Json;
using CoinBucket.Modules.Market.Application.Abstractions;

namespace CoinBucket.Modules.Market.Application.Agent.Tools;

/// <summary>Converts between any listed coin and any supported fiat currency at live prices/FX rates.</summary>
internal sealed class ConvertAmountTool(CoinResolver resolver, IFxService fx) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        """
        {"type":"object","properties":{
          "amount":{"type":"number","description":"Amount of the source asset."},
          "from":{"type":"string","description":"Source: fiat code (USD, VND, EUR, ...) or coin slug/ticker."},
          "to":{"type":"string","description":"Target: fiat code or coin slug/ticker."}
        },"required":["amount","from","to"]}
        """
    );

    public string Name => "convert_amount";

    public string Description =>
        "Convert an amount between coins and fiat currencies at live prices and FX rates (e.g. 0.5 BTC to VND, 1000 USD to ETH, 2 ETH to SOL).";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => false;

    public string Describe(AgentArgs args, string language) =>
        ToolText.L(
            language,
            $"Quy đổi {args.String("amount")} {args.String("from")?.ToUpperInvariant()} → {args.String("to")?.ToUpperInvariant()}",
            $"Converting {args.String("amount")} {args.String("from")?.ToUpperInvariant()} → {args.String("to")?.ToUpperInvariant()}"
        );

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        if (args.Decimal("amount") is not { } amount || amount <= 0m)
        {
            return AgentToolResult.Fail("Argument 'amount' must be a positive number.");
        }

        var snapshot = await fx.GetSnapshotAsync(cancellationToken);
        var rates = snapshot.IsSuccess ? snapshot.Value.Rates : new Dictionary<string, decimal> { ["USD"] = 1m };

        var from = await PriceInUsdAsync(args.String("from"), rates, cancellationToken);
        var to = await PriceInUsdAsync(args.String("to"), rates, cancellationToken);
        if (from is null || to is null)
        {
            return AgentToolResult.Fail(
                $"Unknown asset. Supported fiat: {string.Join(", ", rates.Keys.Order())}; coins must be listed on CoinBucket."
            );
        }

        var usdValue = amount * from.Value.UsdPerUnit;
        var converted = usdValue / to.Value.UsdPerUnit;
        var cards = new[] { from.Value.Coin, to.Value.Coin }.OfType<ResolvedCoin>().Select(c => c.ToCard()).ToList();

        return AgentToolResult.Success(
            new
            {
                amount,
                from = from.Value.Code,
                to = to.Value.Code,
                result = AgentJson.Price(converted),
                usdValue = AgentJson.Price(usdValue),
                rate = AgentJson.Price(from.Value.UsdPerUnit / to.Value.UsdPerUnit),
                fxUpdatedAt = snapshot.IsSuccess ? snapshot.Value.UpdatedAt : (DateTimeOffset?)null,
            },
            $"{amount:0.########} {from.Value.Code} ≈ {AgentJson.Price(converted):#,0.########} {to.Value.Code}",
            cards,
            new AgentLink(ToolText.L(context.Language, "Mở công cụ quy đổi", "Open converter"), "/convert")
        );
    }

    private async Task<(string Code, decimal UsdPerUnit, ResolvedCoin? Coin)?> PriceInUsdAsync(
        string? asset,
        IReadOnlyDictionary<string, decimal> rates,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(asset))
        {
            return null;
        }

        var code = asset.Trim().ToUpperInvariant();
        if (rates.TryGetValue(code, out var perUsd) && perUsd > 0m)
        {
            return (code, 1m / perUsd, null);
        }

        var coin = await resolver.ResolveAsync(asset, cancellationToken);
        return coin is { PriceUsd: > 0m } ? (coin.Symbol, coin.PriceUsd, coin) : null;
    }
}

/// <summary>Profit/loss of a hypothetical or real position at the live price.</summary>
internal sealed class CalculateProfitLossTool(CoinResolver resolver) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        $$"""
        {"type":"object","properties":{
          "coin":{{ToolText.CoinParam}},
          "entryPrice":{"type":"number","description":"Average buy price in USD."},
          "quantity":{"type":"number","description":"Units held. Give this or investedUsd."},
          "investedUsd":{"type":"number","description":"USD invested. Used to derive quantity when quantity is missing."},
          "targetPrice":{"type":"number","description":"Optional target price in USD to project the result at."}
        },"required":["coin","entryPrice"]}
        """
    );

    public string Name => "calculate_profit_loss";

    public string Description =>
        "Compute a position's current value and unrealized profit/loss (absolute and %) from entry price and quantity or invested USD, optionally projecting the result at a target price.";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => false;

    public string Describe(AgentArgs args, string language) =>
        ToolText.L(language, $"Tính lãi/lỗ {ToolText.CoinLabel(args)}", $"Calculating {ToolText.CoinLabel(args)} P&L");

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        var coin = await resolver.ResolveAsync(args.String("coin"), cancellationToken);
        if (coin is null)
        {
            return AgentToolResult.Fail($"Coin '{args.String("coin")}' is not listed on CoinBucket.");
        }

        if (args.Decimal("entryPrice") is not { } entry || entry <= 0m)
        {
            return AgentToolResult.Fail("Argument 'entryPrice' must be a positive number.");
        }

        var quantity =
            args.Decimal("quantity") ?? (args.Decimal("investedUsd") is { } invested ? invested / entry : null);
        if (quantity is not { } qty || qty <= 0m)
        {
            return AgentToolResult.Fail("Provide a positive 'quantity' or 'investedUsd'.");
        }

        var cost = qty * entry;
        var value = qty * coin.PriceUsd;
        var target = args.Decimal("targetPrice");
        return AgentToolResult.Success(
            new
            {
                coin = coin.Symbol,
                quantity = AgentJson.Price(qty),
                entryPriceUsd = AgentJson.Price(entry),
                currentPriceUsd = AgentJson.Price(coin.PriceUsd),
                costUsd = AgentJson.Round(cost),
                valueUsd = AgentJson.Round(value),
                pnlUsd = AgentJson.Round(value - cost),
                pnlPct = AgentJson.Round((value - cost) / cost * 100m),
                atTarget = target is > 0m
                    ? new
                    {
                        targetPriceUsd = AgentJson.Price(target),
                        valueUsd = AgentJson.Round(qty * target.Value),
                        pnlUsd = AgentJson.Round(qty * target.Value - cost),
                        pnlPct = AgentJson.Round((qty * target.Value - cost) / cost * 100m),
                    }
                    : null,
            },
            $"{coin.Symbol} P&L {AgentJson.Round(value - cost):+#,0.##;-#,0.##;0} USD ({AgentJson.Round((value - cost) / cost * 100m):+0.##;-0.##;0}%)",
            [coin.ToCard()]
        );
    }
}

/// <summary>Offers the user a button to a CoinBucket page, pre-filled when possible.</summary>
internal sealed class OpenPageTool(CoinResolver resolver) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        """
        {"type":"object","properties":{
          "page":{"type":"string","enum":["coin","compare","screener","insights","markets","watchlist","alerts","convert"]},
          "coins":{"type":"array","items":{"type":"string"},"description":"Coin(s) for page=coin (1) or page=compare (2-4)."}
        },"required":["page"]}
        """
    );

    public string Name => "open_page";

    public string Description =>
        "Give the user a one-click button to a CoinBucket page (coin detail, comparison, screener, insights, markets, watchlist, alerts, converter). Use when the user asks to open/show/go to something, or to point them to a deeper view.";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => false;

    public string Describe(AgentArgs args, string language) =>
        ToolText.L(language, $"Tạo lối tắt tới {args.String("page")}", $"Linking {args.String("page")} page");

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        var page = args.String("page")?.ToLowerInvariant();
        var coins = new List<ResolvedCoin>();
        foreach (var raw in args.StringList("coins").Take(4))
        {
            if (await resolver.ResolveAsync(raw, cancellationToken) is { } coin && coins.All(c => c.Slug != coin.Slug))
            {
                coins.Add(coin);
            }
        }

        var vi = context.Language == "vi";
        AgentLink? link = page switch
        {
            "coin" when coins.Count > 0 => new($"{coins[0].Name} ({coins[0].Symbol})", $"/coins/{coins[0].Slug}"),
            "compare" when coins.Count >= 2 => new(
                (vi ? "So sánh " : "Compare ") + string.Join(" · ", coins.Select(c => c.Symbol)),
                $"/compare?coins={string.Join(',', coins.Select(c => c.Slug))}"
            ),
            "compare" => new(vi ? "Mở so sánh" : "Open comparison", "/compare"),
            "screener" => new(vi ? "Mở bộ lọc" : "Open screener", "/screener"),
            "insights" => new(vi ? "Mở Insights" : "Open Insights", "/insights"),
            "markets" => new(vi ? "Mở thị trường" : "Open markets", "/"),
            "watchlist" => new(vi ? "Mở danh sách theo dõi" : "Open watchlist", "/watchlist"),
            "alerts" => new(vi ? "Mở cảnh báo giá" : "Open price alerts", "/account/alerts"),
            "convert" => new(vi ? "Mở công cụ quy đổi" : "Open converter", "/convert"),
            _ => null,
        };

        return link is null
            ? AgentToolResult.Fail("Unknown page or missing coins for that page.")
            : AgentToolResult.Success(
                new { link.Href, shownToUser = true },
                link.Label,
                [.. coins.Select(c => c.ToCard())],
                link
            );
    }
}
