using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Wallet.Infrastructure.Custody;

/// <summary>
/// Simulated custody provider (ADR-0007 "simulated implementation"): deterministic, clearly synthetic,
/// fully in-process. Addresses derive from HMAC(seed, userId|network) so a user always gets the same
/// address per network (CUS-003) without storing any key material. Broadcasts return a random tx hash
/// and confirm after <see cref="WalletOptions.CustodySimulatorOptions"/>-driven delay (30 s default).
/// Swap this class for a Fireblocks/BitGo adapter; nothing outside changes.
/// </summary>
internal sealed class SimulatedCustodyProvider(IOptions<WalletOptions> options) : ICustodyProvider
{
    private static readonly string Bech32Charset = "qpzry9x8gf2tvdw0s3jn54khce6mua7l";

    private static readonly string Base58Charset = "123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";

    private readonly ConcurrentDictionary<string, DateTimeOffset> _broadcastsAt = new();

    public Task<GeneratedAddress> GenerateAddressAsync(
        Guid userId,
        string networkCode,
        CancellationToken cancellationToken = default
    )
    {
        var network = networkCode.Trim().ToUpperInvariant();
        var entropy = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(options.Value.CustodySimulator.Seed),
            Encoding.UTF8.GetBytes($"address:{userId}:{network}")
        );

        var address = network switch
        {
            "BTC" => "bc1q" + Encode(entropy, Bech32Charset, 38),
            "ETH" or "BSC" => "0x" + Convert.ToHexString(entropy, 0, 20).ToLowerInvariant(),
            "TRON" => "T" + Encode(entropy, Base58Charset, 33),
            _ => "sim1" + Encode(entropy, Bech32Charset, 32),
        };

        return Task.FromResult(new GeneratedAddress(address, Memo: null));
    }

    public Task<string> BroadcastWithdrawalAsync(
        Guid withdrawalId,
        string networkCode,
        string assetCode,
        decimal amount,
        string address,
        string? memo,
        CancellationToken cancellationToken = default
    )
    {
        var txHash = "0x" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        _broadcastsAt[Key(networkCode, txHash)] = DateTimeOffset.UtcNow;
        return Task.FromResult(txHash);
    }

    public Task<CustodyTransactionStatus> GetTransactionStatusAsync(
        string networkCode,
        string txHash,
        CancellationToken cancellationToken = default
    )
    {
        var delay = TimeSpan.FromSeconds(options.Value.CustodySimulator.ConfirmationSeconds);
        var status =
            _broadcastsAt.TryGetValue(Key(networkCode, txHash), out var broadcastAt)
            && DateTimeOffset.UtcNow - broadcastAt >= delay
                ? CustodyTransactionStatus.Confirmed
                : CustodyTransactionStatus.Pending;
        return Task.FromResult(status);
    }

    private static string Key(string networkCode, string txHash) => $"{networkCode.Trim().ToUpperInvariant()}:{txHash}";

    /// <summary>Maps HMAC bytes onto a target alphabet (not real base32/base58 checksummed encoding —
    /// these addresses are synthetic by design and must never be sent funds).</summary>
    private static string Encode(byte[] entropy, string charset, int length)
    {
        var builder = new StringBuilder(length);
        for (var i = 0; i < length; i++)
        {
            builder.Append(charset[entropy[i % entropy.Length] % charset.Length]);
        }

        return builder.ToString();
    }
}
