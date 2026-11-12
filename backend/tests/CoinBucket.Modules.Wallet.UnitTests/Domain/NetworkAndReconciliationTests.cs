using CoinBucket.Modules.Wallet.Domain.Networks;
using CoinBucket.Modules.Wallet.Domain.Reconciliation;

namespace CoinBucket.Modules.Wallet.UnitTests.Domain;

public class NetworkAndReconciliationTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Network_create_normalizes_code_and_holds_fee_settings()
    {
        var network = Network.Create(
            " btc ",
            "Bitcoin",
            depositEnabled: true,
            withdrawEnabled: false,
            confirmationsRequired: 2,
            "https://mempool.space/tx/{txHash}",
            withdrawFee: 0.00004m,
            minWithdrawAmount: 0.0001m
        );

        network.Code.ShouldBe("BTC");
        network.WithdrawEnabled.ShouldBeFalse();
        network.WithdrawFee.ShouldBe(0.00004m);

        network.Resume();
        network.WithdrawEnabled.ShouldBeTrue();
        network.DepositEnabled.ShouldBeTrue();

        network.Suspend();
        network.WithdrawEnabled.ShouldBeFalse();
        network.DepositEnabled.ShouldBeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Network_rejects_non_positive_confirmation_requirements(int confirmations)
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            Network.Create("BTC", "Bitcoin", true, true, confirmations, "", 0.0001m, 0.001m)
        );
    }

    [Fact]
    public void AssetNetwork_create_trims_empty_contract_address_to_null()
    {
        var mapping = AssetNetwork.Create("USDT", "eth", "   ", true, true, Now);

        mapping.NetworkCode.ShouldBe("ETH");
        mapping.AssetCode.ShouldBe("USDT");
        mapping.ContractAddress.ShouldBeNull();
    }

    [Fact]
    public void ReconciliationCheck_flags_drift_and_health()
    {
        var healthy = ReconciliationCheck.Create(Guid.NewGuid(), Now, "BTC", 5m, 5m, 12);
        healthy.Healthy.ShouldBeTrue();
        healthy.Drift.ShouldBe(0m);

        var drifted = ReconciliationCheck.Create(Guid.NewGuid(), Now, "ETH", 5m, 4.5m, 12);
        drifted.Healthy.ShouldBeFalse();
        drifted.Drift.ShouldBe(0.5m);
    }
}
