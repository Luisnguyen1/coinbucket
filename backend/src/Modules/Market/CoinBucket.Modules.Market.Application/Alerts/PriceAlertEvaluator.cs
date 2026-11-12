using System.Globalization;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Alerts;
using CoinBucket.Modules.Notifications.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Market.Application.Alerts;

/// <summary>
/// Runs after each successful market data sync batch (GRW-001): finds active alerts on the coins whose
/// price just changed, marks the satisfied ones Triggered and notifies their owners. Notification delivery
/// is best-effort — a failure is logged and never breaks the sync pipeline.
/// </summary>
public interface IPriceAlertEvaluator
{
    /// <summary>Evaluates active alerts against one sync batch of tickers. Returns the number triggered.</summary>
    Task<int> EvaluateAsync(IReadOnlyList<TickerDto> tickers, CancellationToken cancellationToken);
}

public sealed partial class PriceAlertEvaluator(
    IMarketDbContext db,
    INotificationsApi notifications,
    IIdentityApi identityApi,
    TimeProvider timeProvider,
    ILogger<PriceAlertEvaluator> logger
) : IPriceAlertEvaluator
{
    public async Task<int> EvaluateAsync(IReadOnlyList<TickerDto> tickers, CancellationToken cancellationToken)
    {
        var prices = tickers
            .GroupBy(t => t.Slug, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(t => t.Timestamp).First(), StringComparer.Ordinal);
        if (prices.Count == 0)
        {
            return 0;
        }

        var slugs = prices.Keys.ToList();
        var active = await db
            .PriceAlerts.Join(db.Coins, a => a.CoinId, c => c.Id, (a, c) => new { Alert = a, Coin = c })
            .Where(row => row.Alert.Status == PriceAlertStatus.Active && slugs.Contains(row.Coin.Slug))
            .ToListAsync(cancellationToken);

        var triggered = active.Where(row => row.Alert.IsConditionMet(prices[row.Coin.Slug].PriceUsd)).ToList();
        if (triggered.Count == 0)
        {
            return 0;
        }

        // Persist the terminal state first: even if notification delivery fails, the alert must not re-fire.
        var now = timeProvider.GetUtcNow();
        foreach (var row in triggered)
        {
            row.Alert.MarkTriggered(now, prices[row.Coin.Slug].PriceUsd);
        }

        await db.SaveChangesAsync(cancellationToken);

        var languages = new Dictionary<Guid, string>();
        foreach (var row in triggered)
        {
            try
            {
                var language = await ResolveLanguageAsync(row.Alert.UserId, languages, cancellationToken);
                var (title, body) = ComposeMessage(row.Alert.Kind, row.Coin.Symbol, prices[row.Coin.Slug], language);
                await notifications.NotifyUserAsync(
                    new UserNotificationRequest(
                        row.Alert.UserId,
                        "price.alert",
                        NotificationCategory.Trading,
                        Title: title,
                        Body: body,
                        Data: $$"""{ "slug": "{{row.Coin.Slug}}", "alertId": "{{row.Alert.Id}}", "kind": "{{PriceAlertKindNames.Write(row.Alert.Kind)}}", "price": "{{FormatPrice(prices[row.Coin.Slug].PriceUsd)}}" }"""
                    ),
                    cancellationToken
                );
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogNotifyFailed(logger, ex, row.Alert.Id);
            }
        }

        LogTriggered(logger, triggered.Count);
        return triggered.Count;
    }

    /// <summary>The user's language per Identity preferences (default "vi"); cached per batch.</summary>
    private async Task<string> ResolveLanguageAsync(
        Guid userId,
        Dictionary<Guid, string> cache,
        CancellationToken cancellationToken
    )
    {
        if (cache.TryGetValue(userId, out var cached))
        {
            return cached;
        }

        string language = "vi";
        try
        {
            var preferences = await identityApi.GetUserPreferencesAsync(userId, cancellationToken);
            if (preferences?.Language is { Length: > 0 } preferred)
            {
                language = preferred;
            }
        }
        catch
        {
            // Best-effort localization: fall back to Vietnamese.
        }

        cache[userId] = language;
        return language;
    }

    internal static (string Title, string Body) ComposeMessage(
        PriceAlertKind kind,
        string symbol,
        TickerDto ticker,
        string language
    )
    {
        var price = FormatPrice(ticker.PriceUsd);
        var isVietnamese = !string.Equals(language, "en", StringComparison.OrdinalIgnoreCase);
        if (isVietnamese)
        {
            var title = $"Cảnh báo giá: {symbol}";
            var body = kind switch
            {
                PriceAlertKind.Above => $"{symbol} đã lên {price} USD, chạm ngưỡng trên bạn đặt.",
                PriceAlertKind.Below => $"{symbol} đã xuống {price} USD, chạm ngưỡng dưới bạn đặt.",
                PriceAlertKind.PercentUp => $"{symbol} đã tăng lên {price} USD, đủ mức tăng bạn theo dõi.",
                PriceAlertKind.PercentDown => $"{symbol} đã giảm xuống {price} USD, đủ mức giảm bạn theo dõi.",
                _ => $"{symbol} hiện ở {price} USD.",
            };
            return (title, body);
        }

        var enTitle = $"Price alert: {symbol}";
        var enBody = kind switch
        {
            PriceAlertKind.Above => $"{symbol} reached {price} USD, crossing your above threshold.",
            PriceAlertKind.Below => $"{symbol} dropped to {price} USD, crossing your below threshold.",
            PriceAlertKind.PercentUp => $"{symbol} climbed to {price} USD, reaching your percent-up move.",
            PriceAlertKind.PercentDown => $"{symbol} fell to {price} USD, reaching your percent-down move.",
            _ => $"{symbol} is now {price} USD.",
        };
        return (enTitle, enBody);
    }

    private static string FormatPrice(decimal price) => price.ToString("0.########", CultureInfo.InvariantCulture);

    [LoggerMessage(Level = LogLevel.Information, Message = "Triggered {Count} price alert(s) after sync")]
    private static partial void LogTriggered(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to notify the owner of alert {AlertId}")]
    private static partial void LogNotifyFailed(ILogger logger, Exception exception, Guid alertId);
}
