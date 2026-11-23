namespace CoinBucket.Modules.Trading.UnitTests;

/// <summary>
/// Deterministic seeded PRNG (SplitMix64) powering the property tests. Note: FsCheck.Xunit 3.6.0 — the
/// version pinned in Directory.Packages.props — binds to xunit 2.4.1, whose assemblies collide with the
/// xunit.v3 used by every test project in this repo (and the shared props file is off limits to this wave).
/// These tests are therefore FsCheck-style: random command sequences over many seeds, reproducible by
/// seed; swap in FsCheck's Prop.ForAll unchanged once core FsCheck is pinned in CPM.
/// </summary>
internal sealed class SeededRandom(long seed)
{
    private ulong _state = (ulong)seed;

    public long NextLong()
    {
        _state += 0x9E3779B97F4A7C15UL;
        var z = _state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return (long)(z ^ (z >> 31));
    }

    public int Next(int maxExclusive)
    {
        if (maxExclusive <= 1)
        {
            return 0;
        }

        return (int)(unchecked((ulong)NextLong()) % (ulong)maxExclusive);
    }

    public T Pick<T>(IReadOnlyList<T> items) => items[Next(items.Count)];
}
