using CoinBucket.Modules.Wallet.Application.Deposits;
using CoinBucket.Modules.Wallet.Application.Withdrawals;
using FluentValidation.TestHelper;

namespace CoinBucket.Modules.Wallet.UnitTests.Application;

public class ValidatorTests
{
    [Fact]
    public void CreateWithdrawal_with_valid_payload_passes()
    {
        var validator = new CreateWithdrawalValidator();

        var result = validator.TestValidate(
            new CreateWithdrawalCommand(Guid.NewGuid(), "ETH", "USDT", "25.5", "0x1234567890abcdef")
        );

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-5")]
    [InlineData("0")]
    [InlineData("1.1234567890123456789")] // 19 decimal places
    public void CreateWithdrawal_rejects_bad_amounts(string amount)
    {
        var validator = new CreateWithdrawalValidator();

        var result = validator.TestValidate(
            new CreateWithdrawalCommand(Guid.NewGuid(), "ETH", "USDT", amount, "0x1234")
        );

        result.ShouldHaveValidationErrorFor(c => c.Amount);
    }

    [Fact]
    public void CreateWithdrawal_rejects_missing_address_and_bad_network()
    {
        var validator = new CreateWithdrawalValidator();

        var result = validator.TestValidate(
            new CreateWithdrawalCommand(Guid.NewGuid(), "way too long network code!!", "USDT", "1", "")
        );

        result.ShouldHaveValidationErrorFor(c => c.Network);
        result.ShouldHaveValidationErrorFor(c => c.Address);
    }

    [Fact]
    public void SimulateDeposit_with_valid_payload_passes()
    {
        var validator = new SimulateDepositValidator();

        var result = validator.TestValidate(new SimulateDepositCommand(Guid.NewGuid(), "TRON", "USDT", "1.25"));

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("nope")]
    public void SimulateDeposit_rejects_bad_amounts(string amount)
    {
        var validator = new SimulateDepositValidator();

        var result = validator.TestValidate(new SimulateDepositCommand(Guid.NewGuid(), "TRON", "USDT", amount));

        result.ShouldHaveValidationErrorFor(c => c.Amount);
    }

    [Fact]
    public void GetOrCreateDepositAddress_requires_network_code()
    {
        var validator = new GetOrCreateDepositAddressValidator();

        var result = validator.TestValidate(new GetOrCreateDepositAddressCommand(Guid.NewGuid(), ""));

        result.ShouldHaveValidationErrorFor(c => c.Network);
    }

    [Fact]
    public void Approve_and_reject_commands_require_ids()
    {
        var approve = new ApproveWithdrawalValidator().TestValidate(
            new ApproveWithdrawalCommand(Guid.Empty, Guid.NewGuid())
        );
        approve.ShouldHaveValidationErrorFor(c => c.WithdrawalId);

        var reject = new RejectWithdrawalValidator().TestValidate(
            new RejectWithdrawalCommand(Guid.NewGuid(), Guid.NewGuid(), "")
        );
        reject.ShouldHaveValidationErrorFor(c => c.Reason);
    }
}
