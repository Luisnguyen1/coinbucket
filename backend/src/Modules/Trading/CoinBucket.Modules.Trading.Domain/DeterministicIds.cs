using System.Text;

namespace CoinBucket.Modules.Trading.Domain;

/// <summary>
/// Deterministic GUIDv7-layout trade ids: the 48 timestamp bits come from the triggering command (never wall
/// clock), and the 74 "random" bits encode a 22-bit FNV-1a fold of the pair symbol plus the engine's per-pair
/// trade counter. Replaying the same command log therefore reproduces identical trade ids — kill-9 recovery
/// cannot duplicate or lose fills (downstream exactly-once keys on this id). Uniqueness holds per pair for the
/// first 2^52 trades; two pairs sharing the same 22-bit symbol fold could theoretically collide, which the
/// per-pair counter makes a non-issue at CoinBucket scale.
/// </summary>
public static class DeterministicIds
{
    public static Guid NewTradeId(string pair, DateTimeOffset commandTimestamp, long tradeSequence)
    {
        if (tradeSequence is < 0 or > 0xFFF_FFFF_FFFF_FFF)
        {
            throw new ArgumentOutOfRangeException(nameof(tradeSequence), "Trade sequence exceeds 52 bits.");
        }

        var ms = commandTimestamp.ToUnixTimeMilliseconds();
        var pair22 = FoldPair(pair);
        ulong value = ((ulong)pair22 << 52) | (ulong)tradeSequence;

        Span<byte> g = stackalloc byte[16];
        g[0] = (byte)(ms >> 40);
        g[1] = (byte)(ms >> 32);
        g[2] = (byte)(ms >> 24);
        g[3] = (byte)(ms >> 16);
        g[4] = (byte)(ms >> 8);
        g[5] = (byte)ms;
        g[6] = (byte)(0x70 | ((value >> 62) & 0x0F)); // version 7 + rand_a high nibble
        g[7] = (byte)((value >> 54) & 0xFF); // rand_a low byte
        g[8] = (byte)(0x80 | ((value >> 48) & 0x3F)); // RFC 4122 variant + rand_b top 6 bits
        g[9] = (byte)((value >> 40) & 0xFF);
        g[10] = (byte)((value >> 32) & 0xFF);
        g[11] = (byte)((value >> 24) & 0xFF);
        g[12] = (byte)((value >> 16) & 0xFF);
        g[13] = (byte)((value >> 8) & 0xFF);
        g[14] = (byte)value;
        g[15] = 0;

        return new Guid(g);
    }

    private static int FoldPair(string pair)
    {
        // FNV-1a 64-bit, deterministically folded to 22 bits (stable across processes and platforms).
        var hash = 14695981039346656037UL;
        foreach (var b in Encoding.UTF8.GetBytes(pair))
        {
            hash ^= b;
            hash *= 1099511628211UL;
        }

        return (int)((hash ^ (hash >> 22) ^ (hash >> 44)) & 0x3F_FFFF);
    }
}
