namespace CoinBucket.Modules.Ledger.Domain.Assets;

/// <summary>
/// A crypto asset the ledger can hold (LED-001): 3–8 uppercase letters, e.g. BTC, USDT. The precision
/// drives <see cref="Money.Money"/> rounding. Seeded with BTC/ETH (8) and USDT/USDC (6); disabling an
/// asset stops new postings without touching existing balances.
/// </summary>
public sealed class Asset
{
    public const int CodeLength = 8;

    // Required by EF Core.
    private Asset() { }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    /// <summary>Decimal places amounts are rounded to; 0–18 per ADR-0005 (numeric(38,18) storage).</summary>
    public int Precision { get; private set; }

    public bool IsActive { get; private set; }

    public static Asset Create(string code, string name, int precision, bool isActive = true)
    {
        ValidateCode(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(precision, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(precision, 18);

        return new Asset
        {
            Code = Normalize(code),
            Name = name.Trim(),
            Precision = precision,
            IsActive = isActive,
        };
    }

    public static string Normalize(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        var normalized = code.Trim().ToUpperInvariant();
        ValidateCode(normalized);
        return normalized;
    }

    public static void ValidateCode(string? code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        code = code.Trim();
        ArgumentOutOfRangeException.ThrowIfLessThan(code.Length, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(code.Length, CodeLength);
        if (code.Any(c => c is (< 'A' or > 'Z') and (< '0' or > '9')))
        {
            throw new ArgumentException("Asset codes are uppercase A–Z and digits.", nameof(code));
        }
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
