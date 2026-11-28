using CoinBucket.Modules.Trading.Application.Ops;

namespace CoinBucket.Modules.Trading.UnitTests;

/// <summary>ADX-002: threshold and severity rules behind the ops dashboard alerts.</summary>
public sealed class OpsAlertEvaluatorTests
{
    private static readonly OpsAlertOptions Options = new();

    [Fact]
    public void Healthy_pair_with_empty_settlement_has_no_alerts()
    {
        var alerts = OpsAlertEvaluator.Evaluate([Pair()], Settlement(), Options);

        alerts.ShouldBeEmpty();
    }

    [Fact]
    public void Down_engine_is_critical_but_a_recovering_engine_is_not_alerted()
    {
        var down = OpsAlertEvaluator.Evaluate([Pair(available: false)], Settlement(), Options);
        down.ShouldContain(a => a.Code == "Ops.EngineDown" && a.Severity == "Critical" && a.Symbol == "BTCUSDT");

        var recovering = OpsAlertEvaluator.Evaluate([Pair(available: false, recovering: true)], Settlement(), Options);
        recovering.ShouldNotContain(a => a.Code == "Ops.EngineDown");
    }

    [Fact]
    public void Queue_projection_and_halt_thresholds_raise_warnings()
    {
        var alerts = OpsAlertEvaluator.Evaluate(
            [
                Pair(
                    status: "halted",
                    queueDepth: Options.QueueDepthWarning,
                    projectionLag: Options.ProjectionLagWarning
                ),
            ],
            Settlement(),
            Options
        );

        alerts.Count(a => a.Severity == "Warning").ShouldBe(3);
        alerts.ShouldContain(a => a.Code == "Ops.EngineQueueHigh");
        alerts.ShouldContain(a => a.Code == "Ops.ProjectionLag");
        alerts.ShouldContain(a => a.Code == "Ops.PairHalted");

        var belowThreshold = OpsAlertEvaluator.Evaluate(
            [Pair(queueDepth: Options.QueueDepthWarning - 1, projectionLag: Options.ProjectionLagWarning - 1)],
            Settlement(),
            Options
        );
        belowThreshold.ShouldBeEmpty();
    }

    [Fact]
    public void Settlement_backlog_moves_from_warning_to_critical()
    {
        var warning = OpsAlertEvaluator.Evaluate(
            [Pair()],
            Settlement(pending: Options.SettlementBacklogWarning),
            Options
        );
        warning.ShouldContain(a => a.Code == "Ops.SettlementBacklog" && a.Severity == "Warning");

        var critical = OpsAlertEvaluator.Evaluate(
            [Pair()],
            Settlement(pending: Options.SettlementBacklogCritical),
            Options
        );
        critical.ShouldContain(a => a.Code == "Ops.SettlementBacklog" && a.Severity == "Critical");
    }

    [Fact]
    public void Stale_settlement_raises_a_critical_alert()
    {
        var alerts = OpsAlertEvaluator.Evaluate(
            [Pair()],
            Settlement(oldestPendingAgeSeconds: Options.SettlementOldestAgeSecondsCritical),
            Options
        );

        alerts.ShouldContain(a => a.Code == "Ops.SettlementStale" && a.Severity == "Critical");
    }

    private static ExchangeOpsPairDto Pair(
        string symbol = "BTCUSDT",
        string status = "trading",
        bool available = true,
        bool recovering = false,
        int queueDepth = 0,
        long projectionLag = 0
    ) =>
        new(
            symbol,
            status,
            new EngineOpsStatsDto(
                available,
                recovering,
                LastSequence: 10,
                LastSnapshotSequence: 10,
                QueueDepth: queueDepth,
                CommandLatencyP50Ms: 1.5,
                CommandLatencyP99Ms: 2.5,
                LastCommandAt: DateTimeOffset.UnixEpoch
            ),
            projectionLag,
            Volume24h: "1",
            QuoteVolume24h: "1",
            TradeCount24h: 1,
            OpenOrders: new ExchangeOpsOpenOrdersDto(0, 0, "0", "0")
        );

    private static ExchangeOpsSettlementDto Settlement(
        int pending = 0,
        int failed = 0,
        long oldestPendingAgeSeconds = 0
    ) => new(pending, failed, oldestPendingAgeSeconds);
}
