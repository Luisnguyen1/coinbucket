using System.Text.Json;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Trading.Infrastructure.Projections;

/// <summary>
/// ADX-002: cho phép staff thử lại một job quyết toán đang lỗi ngay lập tức thay vì chờ worker quét.
/// Dùng lại <see cref="TradeSettlementService"/> nên vẫn exactly-once (khóa idempotency <c>trade:{tradeId}</c>).
/// </summary>
public sealed class SettlementRetryService(
    IDbContextFactory<TradingDbContext> dbFactory,
    TradeSettlementService settlement,
    IAuditLog audit
)
{
    public const int ReasonMinLength = 10;
    public const int ReasonMaxLength = 1024;

    public async Task<Result> RetryAsync(
        Guid tradeId,
        Guid actorUserId,
        string? reason,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken
    )
    {
        // Lý do bắt buộc: thao tác này ghi thẳng vào sổ cái nên phải truy vết được ai và vì sao.
        var trimmedReason = reason?.Trim() ?? string.Empty;
        if (trimmedReason.Length < ReasonMinLength)
        {
            return Result.Failure(TradingErrors.RetryReasonRequired());
        }

        if (trimmedReason.Length > ReasonMaxLength)
        {
            return Result.Failure(TradingErrors.RetryReasonTooLong(ReasonMaxLength));
        }

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);

        var trade = await db.TradeExecutions.FirstOrDefaultAsync(t => t.TradeId == tradeId, cancellationToken);
        if (trade is null)
        {
            return Result.Failure(TradingErrors.TradeNotFound(tradeId));
        }

        // Đã quyết toán rồi: trả thành công luôn, không ghi thêm bút toán nào.
        if (trade.SettledAt is not null)
        {
            return Result.Success();
        }

        var pair = await db.Pairs.AsNoTracking().FirstOrDefaultAsync(p => p.Symbol == trade.Pair, cancellationToken);
        if (pair is null)
        {
            return Result.Failure(TradingErrors.PairNotFound(trade.Pair));
        }

        var settled = await settlement.SettleAsync(db, trade, PairSettlementInfo.From(pair), cancellationToken);
        if (!settled)
        {
            return Result.Failure(TradingErrors.SettlementFailed(tradeId));
        }

        await audit.AppendAsync(
            new AuditEntryInput(
                "Trading.SettlementRetried",
                AuditActorType.Admin,
                actorUserId,
                "TradeExecution",
                tradeId,
                ipAddress,
                userAgent,
                BeforeJson: null,
                // JsonSerializer để lý do (chuỗi người dùng nhập) không làm hỏng JSON audit.
                AfterJson: JsonSerializer.Serialize(
                    new
                    {
                        tradeId,
                        pair = trade.Pair,
                        reason = trimmedReason,
                    }
                )
            ),
            cancellationToken
        );

        return Result.Success();
    }
}
