using CoinBucket.Modules.Trading.Application.Abstractions;

namespace CoinBucket.Modules.Trading.Infrastructure.Engine;

/// <summary>
/// ADX-002: cầu nối giữa <see cref="TradingEngineHost"/> (nơi giữ bộ đếm) và tầng Application.
/// Không có state riêng — chỉ chuyển tiếp ảnh chụp số liệu.
/// </summary>
public sealed class EngineStatsProvider(TradingEngineHost host) : IEngineStatsProvider
{
    public bool EngineEnabled => host.EngineEnabled;

    public IReadOnlyList<EnginePairStats> GetPairs() => host.GetStats();
}
