using System.Text.Json;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.Modules.Market.Application.Alerts;
using CoinBucket.Modules.Market.Application.Coins;
using CoinBucket.Modules.Market.Application.Watchlists;

namespace CoinBucket.Modules.Market.Application.Agent.Tools;

// Personal tools act only on the signed-in caller: the user id always comes from AgentToolContext (derived from
// the authenticated request), never from model arguments. The agent only offers them to authenticated users.

internal sealed class GetMyWatchlistTool(IQueryHandler<GetWatchlistQuery, IReadOnlyList<CoinSummaryDto>> watchlist)
    : IAgentTool
{
    public string Name => "get_my_watchlist";

    public string Description => "The signed-in user's watchlist with live prices and 24h changes.";

    public JsonElement Parameters => AgentJson.EmptySchema;

    public bool RequiresUser => true;

    public string Describe(AgentArgs args, string language) =>
        ToolText.L(language, "Đọc danh sách theo dõi của bạn", "Reading your watchlist");

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        if (context.UserId is not { } userId)
        {
            return AgentToolResult.Fail("The user is not signed in.");
        }

        var result = await watchlist.Handle(new GetWatchlistQuery(userId), cancellationToken);
        if (result.IsFailure)
        {
            return AgentToolResult.FromError(result.Error);
        }

        var items = result.Value;
        return AgentToolResult.Success(
            new { count = items.Count, coins = items.Select(ToolText.Summary) },
            ToolText.L(context.Language, $"{items.Count} coin đang theo dõi", $"{items.Count} watched coin(s)"),
            [.. items.Take(8).Select(ToolText.Card)],
            new AgentLink(ToolText.L(context.Language, "Mở danh sách theo dõi", "Open watchlist"), "/watchlist")
        );
    }
}

internal sealed class UpdateWatchlistTool(
    CoinResolver resolver,
    ICommandHandler<AddToWatchlistCommand> add,
    ICommandHandler<RemoveFromWatchlistCommand> remove
) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        """
        {"type":"object","properties":{
          "action":{"type":"string","enum":["add","remove"]},
          "coins":{"type":"array","items":{"type":"string"},"minItems":1,"maxItems":10,"description":"Coin slugs, tickers or names."}
        },"required":["action","coins"]}
        """
    );

    public string Name => "update_watchlist";

    public bool Mutates => true;

    public string Description =>
        "Add coins to or remove coins from the signed-in user's watchlist. Only call when the user explicitly asks.";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => true;

    public string Describe(AgentArgs args, string language)
    {
        var list = string.Join(", ", args.StringList("coins").Select(c => c.ToUpperInvariant()));
        return args.String("action") == "remove"
            ? ToolText.L(language, $"Bỏ theo dõi {list}", $"Removing {list} from watchlist")
            : ToolText.L(language, $"Thêm {list} vào theo dõi", $"Adding {list} to watchlist");
    }

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        if (context.UserId is not { } userId)
        {
            return AgentToolResult.Fail("The user is not signed in.");
        }

        var action = args.String("action")?.ToLowerInvariant();
        if (action is not ("add" or "remove"))
        {
            return AgentToolResult.Fail("Argument 'action' must be 'add' or 'remove'.");
        }

        var done = new List<ResolvedCoin>();
        var failed = new List<string>();
        foreach (var raw in args.StringList("coins").Take(10))
        {
            var coin = await resolver.ResolveAsync(raw, cancellationToken);
            if (coin is null)
            {
                failed.Add($"{raw}: not listed");
                continue;
            }

            var result =
                action == "add"
                    ? await add.Handle(new AddToWatchlistCommand(userId, coin.Slug), cancellationToken)
                    : await remove.Handle(new RemoveFromWatchlistCommand(userId, coin.Slug), cancellationToken);

            if (result.IsSuccess)
            {
                done.Add(coin);
            }
            else
            {
                failed.Add($"{coin.Symbol}: {result.Error.Description}");
            }
        }

        if (done.Count == 0)
        {
            return AgentToolResult.Fail(failed.Count > 0 ? string.Join("; ", failed) : "No coins given.");
        }

        var symbols = string.Join(", ", done.Select(c => c.Symbol));
        return AgentToolResult.Success(
            new
            {
                action,
                updated = done.Select(c => c.Slug),
                failed,
            },
            action == "add"
                ? ToolText.L(context.Language, $"Đã thêm {symbols}", $"Added {symbols}")
                : ToolText.L(context.Language, $"Đã bỏ {symbols}", $"Removed {symbols}"),
            [.. done.Select(c => c.ToCard())],
            new AgentLink(ToolText.L(context.Language, "Mở danh sách theo dõi", "Open watchlist"), "/watchlist"),
            "watchlist"
        );
    }
}

internal sealed class ListMyAlertsTool(IQueryHandler<GetPriceAlertsQuery, IReadOnlyList<PriceAlertDto>> alerts)
    : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        """{"type":"object","properties":{"status":{"type":"string","enum":["active","triggered","canceled"],"description":"Optional status filter."}}}"""
    );

    public string Name => "list_my_price_alerts";

    public string Description => "The signed-in user's price alerts (id, coin, condition, status, trigger info).";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => true;

    public string Describe(AgentArgs args, string language) =>
        ToolText.L(language, "Đọc cảnh báo giá của bạn", "Reading your price alerts");

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        if (context.UserId is not { } userId)
        {
            return AgentToolResult.Fail("The user is not signed in.");
        }

        var result = await alerts.Handle(new GetPriceAlertsQuery(userId, args.String("status")), cancellationToken);
        if (result.IsFailure)
        {
            return AgentToolResult.FromError(result.Error);
        }

        var items = result.Value;
        return AgentToolResult.Success(
            new
            {
                count = items.Count,
                alerts = items
                    .Take(30)
                    .Select(a => new
                    {
                        a.Id,
                        a.Slug,
                        a.Symbol,
                        a.Kind,
                        valueUsd = AgentJson.Price(a.Value),
                        a.Percent,
                        a.Status,
                        a.CreatedAt,
                        a.TriggeredAt,
                        triggerPriceUsd = AgentJson.Price(a.TriggerPrice),
                    }),
            },
            ToolText.L(context.Language, $"{items.Count} cảnh báo", $"{items.Count} alert(s)"),
            null,
            new AgentLink(ToolText.L(context.Language, "Mở cảnh báo giá", "Open price alerts"), "/account/alerts")
        );
    }
}

internal sealed class CreatePriceAlertTool(
    CoinResolver resolver,
    ICommandHandler<CreatePriceAlertCommand, PriceAlertDto> create
) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        $$"""
        {"type":"object","properties":{
          "coin":{{ToolText.CoinParam}},
          "kind":{"type":"string","enum":["above","below","percentUp","percentDown"],"description":"above/below = absolute USD price; percentUp/percentDown = % move from the current price."},
          "value":{"type":"number","description":"USD price for kind above/below."},
          "percent":{"type":"number","description":"Percent for kind percentUp/percentDown."}
        },"required":["coin","kind"]}
        """
    );

    public string Name => "create_price_alert";

    public bool Mutates => true;

    public string Description =>
        "Create a price alert for the signed-in user (notifies when price goes above/below a USD level or moves by a %). Only call when the user explicitly asks.";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => true;

    public string Describe(AgentArgs args, string language)
    {
        var condition = args.String("kind") switch
        {
            "below" => $"< ${args.String("value")}",
            "percentUp" => $"+{args.String("percent")}%",
            "percentDown" => $"-{args.String("percent")}%",
            _ => $"> ${args.String("value")}",
        };
        return ToolText.L(
            language,
            $"Tạo cảnh báo {ToolText.CoinLabel(args)} {condition}",
            $"Creating alert {ToolText.CoinLabel(args)} {condition}"
        );
    }

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        if (context.UserId is not { } userId)
        {
            return AgentToolResult.Fail("The user is not signed in.");
        }

        var coin = await resolver.ResolveAsync(args.String("coin"), cancellationToken);
        if (coin is null)
        {
            return AgentToolResult.Fail($"Coin '{args.String("coin")}' is not listed on CoinBucket.");
        }

        var kind = args.String("kind")?.Replace("_", "", StringComparison.Ordinal).ToLowerInvariant() switch
        {
            "above" => "above",
            "below" => "below",
            "percentup" => "percentUp",
            "percentdown" => "percentDown",
            _ => null,
        };
        if (kind is null)
        {
            return AgentToolResult.Fail("Argument 'kind' must be above, below, percentUp or percentDown.");
        }

        var isPercent = kind is "percentUp" or "percentDown";
        var result = await create.Handle(
            new CreatePriceAlertCommand(
                userId,
                coin.Slug,
                kind,
                isPercent ? null : args.Decimal("value"),
                isPercent ? args.Decimal("percent") : null
            ),
            cancellationToken
        );
        if (result.IsFailure)
        {
            return AgentToolResult.FromError(result.Error);
        }

        var a = result.Value;
        var condition = isPercent
            ? $"{(kind == "percentUp" ? "+" : "-")}{a.Percent:0.##}%"
            : $"{(kind == "above" ? ">" : "<")} ${AgentJson.Price(a.Value)}";
        return AgentToolResult.Success(
            new
            {
                a.Id,
                a.Symbol,
                a.Kind,
                thresholdUsd = AgentJson.Price(a.Value),
                a.Percent,
                a.Status,
                currentPriceUsd = AgentJson.Price(coin.PriceUsd),
            },
            ToolText.L(
                context.Language,
                $"Đã tạo cảnh báo {a.Symbol} {condition}",
                $"Alert set: {a.Symbol} {condition}"
            ),
            [coin.ToCard()],
            new AgentLink(ToolText.L(context.Language, "Mở cảnh báo giá", "Open price alerts"), "/account/alerts"),
            "alerts"
        );
    }
}

internal sealed class DeletePriceAlertTool(ICommandHandler<DeletePriceAlertCommand> delete) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        """{"type":"object","properties":{"alertId":{"type":"string","description":"Alert id from list_my_price_alerts."}},"required":["alertId"]}"""
    );

    public string Name => "delete_price_alert";

    public bool Mutates => true;

    public string Description =>
        "Cancel one of the signed-in user's price alerts by id (get ids from list_my_price_alerts). Only call when the user explicitly asks.";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => true;

    public string Describe(AgentArgs args, string language) =>
        ToolText.L(language, "Hủy cảnh báo giá", "Cancelling price alert");

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        if (context.UserId is not { } userId)
        {
            return AgentToolResult.Fail("The user is not signed in.");
        }

        if (!Guid.TryParse(args.String("alertId"), out var alertId))
        {
            return AgentToolResult.Fail("Argument 'alertId' must be an alert id from list_my_price_alerts.");
        }

        var result = await delete.Handle(new DeletePriceAlertCommand(userId, alertId), cancellationToken);
        return result.IsFailure
            ? AgentToolResult.FromError(result.Error)
            : AgentToolResult.Success(
                new { alertId, status = "canceled" },
                ToolText.L(context.Language, "Đã hủy cảnh báo", "Alert cancelled"),
                null,
                null,
                "alerts"
            );
    }
}
