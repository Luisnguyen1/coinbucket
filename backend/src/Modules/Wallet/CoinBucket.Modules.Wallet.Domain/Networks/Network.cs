namespace CoinBucket.Modules.Wallet.Domain.Networks;

/// <summary>A withdrawal/deposit blockchain network (BTC, ETH, BSC, TRON…). CUS-002.</summary>
public sealed class Network
{
    public const int CodeMaxLength = 16;
    public const int NameMaxLength = 64;
    public const int ExplorerTemplateMaxLength = 512;

    // Required by EF Core.
    private Network() { }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    /// <summary>Network-wide kill switch; also enforced per asset-network mapping.</summary>
    public bool DepositEnabled { get; private set; }

    public bool WithdrawEnabled { get; private set; }

    /// <summary>Confirmations required before a deposit is credited (per network, per ADR-0007).</summary>
    public int ConfirmationsRequired { get; private set; }

    /// <summary>Template with a <c>{txHash}</c> placeholder, e.g. https://mempool.space/tx/{txHash}.</summary>
    public string BlockExplorerUrlTemplate { get; private set; } = string.Empty;

    /// <summary>Flat network fee charged on withdrawals (decimal per ADR-0005; never double).</summary>
    public decimal WithdrawFee { get; private set; }

    public decimal MinWithdrawAmount { get; private set; }

    public bool IsActive { get; private set; }

    public static Network Create(
        string code,
        string name,
        bool depositEnabled,
        bool withdrawEnabled,
        int confirmationsRequired,
        string blockExplorerUrlTemplate,
        decimal withdrawFee,
        decimal minWithdrawAmount,
        bool isActive = true
    )
    {
        var normalized = Normalize(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, NameMaxLength);
        ArgumentOutOfRangeException.ThrowIfLessThan(confirmationsRequired, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(withdrawFee);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minWithdrawAmount);
        if (!string.IsNullOrWhiteSpace(blockExplorerUrlTemplate))
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(blockExplorerUrlTemplate.Length, ExplorerTemplateMaxLength);
        }

        return new Network
        {
            Code = normalized,
            Name = name.Trim(),
            DepositEnabled = depositEnabled,
            WithdrawEnabled = withdrawEnabled,
            ConfirmationsRequired = confirmationsRequired,
            BlockExplorerUrlTemplate = blockExplorerUrlTemplate?.Trim() ?? string.Empty,
            WithdrawFee = withdrawFee,
            MinWithdrawAmount = minWithdrawAmount,
            IsActive = isActive,
        };
    }

    /// <summary>Suspends both directions (incident kill switch, CUS-002 acceptance criterion).</summary>
    public void Suspend()
    {
        DepositEnabled = false;
        WithdrawEnabled = false;
    }

    public void Resume()
    {
        DepositEnabled = true;
        WithdrawEnabled = true;
    }

    public static string Normalize(string code) =>
        (code ?? string.Empty).Trim().ToUpperInvariant() is { Length: > 0 } normalized
            ? normalized
            : throw new ArgumentException("Network code is required.", nameof(code));
}
