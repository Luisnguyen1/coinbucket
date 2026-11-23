namespace CoinBucket.Modules.Wallet.Domain.Networks;

/// <summary>
/// Mapping between a ledger asset code (BTC, ETH, USDT… — owned by the Ledger module, referenced by
/// code only) and a network. Token contracts (USDT on ETH, USDT on TRON) add a contract address.
/// Unique per (assetCode, networkCode) — the configurable asset-network matrix of CUS-002.
/// </summary>
public sealed class AssetNetwork
{
    public const int AssetCodeMaxLength = 8;
    public const int ContractAddressMaxLength = 128;

    // Required by EF Core.
    private AssetNetwork() { }

    public Guid Id { get; private set; }

    public string AssetCode { get; private set; } = string.Empty;

    public string NetworkCode { get; private set; } = string.Empty;

    /// <summary>Token contract address for native assets of the chain (BTC on BTC) this is null.</summary>
    public string? ContractAddress { get; private set; }

    /// <summary>Per-asset suspension on top of the network-level toggles.</summary>
    public bool DepositEnabled { get; private set; }

    public bool WithdrawEnabled { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static AssetNetwork Create(
        string assetCode,
        string networkCode,
        string? contractAddress,
        bool depositEnabled,
        bool withdrawEnabled,
        DateTimeOffset createdAt
    )
    {
        var address = contractAddress?.Trim();
        if (address?.Length == 0)
        {
            address = null;
        }

        if (address is not null)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(address.Length, ContractAddressMaxLength);
        }

        return new AssetNetwork
        {
            Id = Guid.CreateVersion7(),
            AssetCode = assetCode.Trim().ToUpperInvariant(),
            NetworkCode = Network.Normalize(networkCode),
            ContractAddress = address,
            DepositEnabled = depositEnabled,
            WithdrawEnabled = withdrawEnabled,
            CreatedAt = createdAt,
        };
    }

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
}
