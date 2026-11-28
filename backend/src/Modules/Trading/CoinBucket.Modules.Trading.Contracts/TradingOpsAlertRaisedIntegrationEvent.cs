using CoinBucket.BuildingBlocks.Application.Events;

namespace CoinBucket.Modules.Trading.Contracts;

/// <summary>
/// ADX-002: một cảnh báo vận hành sàn mới vừa được phát hiện (backlog settlement, engine dừng, ...).
/// Notifications/on-call có thể tiêu thụ để gửi thông báo; worker chỉ phát một lần cho mỗi cảnh báo mới.
/// </summary>
public sealed record TradingOpsAlertRaisedIntegrationEvent(
    Guid Id,
    DateTimeOffset OccurredAt,
    string Code,
    string Severity,
    string Message,
    string? Symbol
) : IIntegrationEvent;
