using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.Modules.Trading.Application.Ops;
using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Infrastructure.Locking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace CoinBucket.Modules.Trading.Infrastructure.Workers;

/// <summary>
/// ADX-002: mỗi 30 giây tính lại cảnh báo vận hành. Cảnh báo MỚI (chưa có ở lần trước) được ghi log và
/// publish <see cref="TradingOpsAlertRaisedIntegrationEvent"/> đúng một lần. Leader-gated trên Redis để
/// nhiều replica không gửi trùng.
/// </summary>
internal sealed partial class TradingOpsAlertWorker(
    IServiceScopeFactory scopeFactory,
    IConnectionMultiplexer redis,
    TimeProvider time,
    ILogger<TradingOpsAlertWorker> logger
) : BackgroundService
{
    private const string LockKey = "coinbucket:trading:ops-alerts";

    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        var previous = new HashSet<string>(StringComparer.Ordinal);
        do
        {
            try
            {
                var handle = await TradingLeaderLock.TryAcquireAsync(
                    redis.GetDatabase(),
                    LockKey,
                    Interval * 2,
                    stoppingToken
                );
                if (handle is null)
                {
                    continue;
                }

                await using (handle)
                {
                    previous = await EvaluateAsync(previous, stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                LogEvaluateFailed(logger, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task<HashSet<string>> EvaluateAsync(HashSet<string> previous, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<
            IQueryHandler<GetExchangeOpsOverviewQuery, ExchangeOpsOverviewDto>
        >();
        var result = await handler.Handle(new GetExchangeOpsOverviewQuery(), cancellationToken);
        if (result.IsFailure)
        {
            return previous;
        }

        var eventBus = scope.ServiceProvider.GetRequiredService<IEventBus>();
        var current = new HashSet<string>(StringComparer.Ordinal);
        foreach (var alert in result.Value.Alerts)
        {
            // Khóa nhận diện cảnh báo: cùng mã + cùng cặp = cùng một cảnh báo.
            var key = $"{alert.Code}:{alert.Symbol}";
            current.Add(key);
            if (previous.Contains(key))
            {
                continue;
            }

            if (string.Equals(alert.Severity, "Critical", StringComparison.Ordinal))
            {
                LogCriticalAlert(logger, alert.Code, alert.Symbol, alert.Message);
            }
            else
            {
                LogWarningAlert(logger, alert.Code, alert.Symbol, alert.Message);
            }

            await eventBus.PublishAsync(
                new TradingOpsAlertRaisedIntegrationEvent(
                    Guid.CreateVersion7(),
                    time.GetUtcNow(),
                    alert.Code,
                    alert.Severity,
                    alert.Message,
                    alert.Symbol
                ),
                cancellationToken
            );
        }

        return current;
    }

    [LoggerMessage(Level = LogLevel.Critical, Message = "Trading ops alert {Code} ({Symbol}): {Message}")]
    private static partial void LogCriticalAlert(ILogger logger, string code, string? symbol, string message);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trading ops alert {Code} ({Symbol}): {Message}")]
    private static partial void LogWarningAlert(ILogger logger, string code, string? symbol, string message);

    [LoggerMessage(Level = LogLevel.Error, Message = "Trading ops alert evaluation failed; retrying on next tick")]
    private static partial void LogEvaluateFailed(ILogger logger, Exception exception);
}
