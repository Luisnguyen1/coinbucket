namespace CoinBucket.Modules.Trading.Application.Ops;

/// <summary>
/// Ngưỡng cảnh báo vận hành sàn (ADX-002), bind từ section <c>Trading:Ops:Alerts</c>.
/// Giá trị mặc định đủ an toàn cho một sàn nhỏ; production chỉnh qua cấu hình.
/// </summary>
public sealed class OpsAlertOptions
{
    public const string SectionName = "Trading:Ops:Alerts";

    /// <summary>Backlog settlement (số job chưa quyết toán) bắt đầu cảnh báo.</summary>
    public int SettlementBacklogWarning { get; set; } = 100;

    /// <summary>Backlog settlement mức nghiêm trọng.</summary>
    public int SettlementBacklogCritical { get; set; } = 1_000;

    /// <summary>Job settlement chưa xong lâu hơn ngưỡng này (giây) là Critical.</summary>
    public int SettlementOldestAgeSecondsCritical { get; set; } = 120;

    /// <summary>Job chưa quyết toán lâu hơn ngưỡng này (giây) được coi là "failed" (đã thử lại nhưng chưa xong).</summary>
    public int SettlementFailedAfterSeconds { get; set; } = 60;

    /// <summary>Độ trễ chiếu dữ liệu thị trường (số sequence) bắt đầu cảnh báo.</summary>
    public int ProjectionLagWarning { get; set; } = 1_000;

    /// <summary>Số lệnh đang chờ trong hàng đợi engine bắt đầu cảnh báo.</summary>
    public int QueueDepthWarning { get; set; } = 5_000;
}

/// <summary>Một cảnh báo hiển thị trên dashboard. <c>Severity</c> là "Warning" hoặc "Critical".</summary>
public sealed record OpsAlertDto(string Severity, string Code, string Message, string? Symbol);

/// <summary>
/// Tính cảnh báo từ ảnh chụp số liệu. Hàm thuần (không IO) để dễ test và dùng lại cho worker.
/// Mã cảnh báo ổn định: Ops.SettlementBacklog, Ops.SettlementStale, Ops.ProjectionLag,
/// Ops.EngineQueueHigh, Ops.EngineDown, Ops.PairHalted.
/// </summary>
public static class OpsAlertEvaluator
{
    public static IReadOnlyList<OpsAlertDto> Evaluate(
        IReadOnlyList<ExchangeOpsPairDto> pairs,
        ExchangeOpsSettlementDto settlement,
        OpsAlertOptions options
    )
    {
        var alerts = new List<OpsAlertDto>();

        foreach (var pair in pairs)
        {
            if (!pair.Engine.Available && !pair.Engine.Recovering)
            {
                alerts.Add(
                    new OpsAlertDto(
                        "Critical",
                        "Ops.EngineDown",
                        $"Engine cho cặp {pair.Symbol} không hoạt động.",
                        pair.Symbol
                    )
                );
            }

            if (pair.Engine.QueueDepth >= options.QueueDepthWarning)
            {
                alerts.Add(
                    new OpsAlertDto(
                        "Warning",
                        "Ops.EngineQueueHigh",
                        $"Hàng đợi engine của {pair.Symbol} đang có {pair.Engine.QueueDepth} lệnh chờ.",
                        pair.Symbol
                    )
                );
            }

            if (pair.ProjectionLag >= options.ProjectionLagWarning)
            {
                alerts.Add(
                    new OpsAlertDto(
                        "Warning",
                        "Ops.ProjectionLag",
                        $"Dữ liệu thị trường của {pair.Symbol} chậm {pair.ProjectionLag} sequence so với engine.",
                        pair.Symbol
                    )
                );
            }

            if (!string.Equals(pair.Status, "trading", StringComparison.OrdinalIgnoreCase))
            {
                alerts.Add(
                    new OpsAlertDto(
                        "Warning",
                        "Ops.PairHalted",
                        $"Cặp {pair.Symbol} đang bị dừng giao dịch.",
                        pair.Symbol
                    )
                );
            }
        }

        if (settlement.Pending >= options.SettlementBacklogCritical)
        {
            alerts.Add(
                new OpsAlertDto(
                    "Critical",
                    "Ops.SettlementBacklog",
                    $"Có {settlement.Pending} giao dịch chưa quyết toán (ngưỡng nghiêm trọng {options.SettlementBacklogCritical}).",
                    null
                )
            );
        }
        else if (settlement.Pending >= options.SettlementBacklogWarning)
        {
            alerts.Add(
                new OpsAlertDto(
                    "Warning",
                    "Ops.SettlementBacklog",
                    $"Có {settlement.Pending} giao dịch chưa quyết toán (ngưỡng cảnh báo {options.SettlementBacklogWarning}).",
                    null
                )
            );
        }

        if (settlement.OldestPendingAgeSeconds >= options.SettlementOldestAgeSecondsCritical)
        {
            alerts.Add(
                new OpsAlertDto(
                    "Critical",
                    "Ops.SettlementStale",
                    $"Giao dịch chưa quyết toán cũ nhất đã {settlement.OldestPendingAgeSeconds} giây.",
                    null
                )
            );
        }

        return alerts;
    }
}
