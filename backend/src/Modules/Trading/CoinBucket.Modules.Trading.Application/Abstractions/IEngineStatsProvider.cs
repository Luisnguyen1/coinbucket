namespace CoinBucket.Modules.Trading.Application.Abstractions;

/// <summary>
/// Số liệu vận hành của một engine cặp giao dịch (ADX-002). Đây là ảnh chụp nhanh (snapshot) tại thời điểm
/// gọi: không giữ khóa và không ảnh hưởng tới vòng lặp khớp lệnh.
/// </summary>
public sealed record EnginePairStats(
    string Symbol,
    bool Available,
    bool Recovering,
    long LastSequence,
    long LastSnapshotSequence,
    int QueueDepth,
    double CommandLatencyP50Ms,
    double CommandLatencyP99Ms,
    DateTimeOffset? LastCommandAt
);

/// <summary>
/// Nguồn số liệu in-memory cho dashboard vận hành sàn (ADX-002). Engine ghi số liệu, endpoint chỉ đọc.
/// </summary>
public interface IEngineStatsProvider
{
    /// <summary>True khi engine host đã khởi động và đang nhận lệnh.</summary>
    bool EngineEnabled { get; }

    /// <summary>Ảnh chụp trạng thái của tất cả cặp đã đăng ký, sắp xếp theo symbol.</summary>
    IReadOnlyList<EnginePairStats> GetPairs();
}
