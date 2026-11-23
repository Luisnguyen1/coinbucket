using CoinBucket.Modules.Market.Domain.Alerts;

namespace CoinBucket.Modules.Market.UnitTests.Domain;

public class PriceAlertTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(PriceAlertKind.Above, 100.0, 100.0, true)] // boundary is inclusive
    [InlineData(PriceAlertKind.Above, 100.0, 99.999, false)]
    [InlineData(PriceAlertKind.Below, 50.0, 50.0, true)]
    [InlineData(PriceAlertKind.Below, 50.0, 50.001, false)]
    public void Threshold_kinds_compare_price_inclusively(
        PriceAlertKind kind,
        double threshold,
        double price,
        bool expected
    )
    {
        var alert = PriceAlert.Create(Guid.NewGuid(), Guid.NewGuid(), kind, (decimal)threshold, null, Now);

        alert.IsConditionMet((decimal)price).ShouldBe(expected);
    }

    [Fact]
    public void PercentUp_fires_when_price_rose_the_threshold_percent_since_creation()
    {
        var alert = PriceAlert.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            PriceAlertKind.PercentUp,
            thresholdValue: 100m, // reference price at creation
            thresholdPct: 10m,
            Now
        );

        alert.IsConditionMet(109.999m).ShouldBeFalse();
        alert.IsConditionMet(110m).ShouldBeTrue();
        alert.IsConditionMet(125m).ShouldBeTrue();
    }

    [Fact]
    public void PercentDown_fires_when_price_fell_the_threshold_percent_since_creation()
    {
        var alert = PriceAlert.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            PriceAlertKind.PercentDown,
            thresholdValue: 200m,
            thresholdPct: 25m,
            Now
        );

        alert.IsConditionMet(151m).ShouldBeFalse();
        alert.IsConditionMet(150m).ShouldBeTrue();
        alert.IsConditionMet(100m).ShouldBeTrue();
    }

    [Fact]
    public void MarkTriggered_captures_time_and_price_and_never_re_fires()
    {
        var alert = PriceAlert.Create(Guid.NewGuid(), Guid.NewGuid(), PriceAlertKind.Above, 100m, null, Now);

        alert.MarkTriggered(Now.AddMinutes(5), 123.45m);
        alert.Status.ShouldBe(PriceAlertStatus.Triggered);
        alert.TriggeredAt.ShouldBe(Now.AddMinutes(5));
        alert.TriggerPrice.ShouldBe(123.45m);

        // A second trigger attempt is ignored.
        alert.MarkTriggered(Now.AddMinutes(6), 200m);
        alert.TriggerPrice.ShouldBe(123.45m);
    }

    [Fact]
    public void Cancel_is_idempotent_and_only_leaves_active_alerts()
    {
        var alert = PriceAlert.Create(Guid.NewGuid(), Guid.NewGuid(), PriceAlertKind.Below, 10m, null, Now);

        alert.Cancel(Now.AddMinutes(1));
        alert.Status.ShouldBe(PriceAlertStatus.Canceled);

        alert.Cancel(Now.AddMinutes(2));
        alert.Status.ShouldBe(PriceAlertStatus.Canceled);

        // A triggered alert cannot be canceled into something else.
        var triggered = PriceAlert.Create(Guid.NewGuid(), Guid.NewGuid(), PriceAlertKind.Below, 10m, null, Now);
        triggered.MarkTriggered(Now, 9m);
        triggered.Cancel(Now.AddMinutes(1));
        triggered.Status.ShouldBe(PriceAlertStatus.Triggered);
    }

    [Fact]
    public void Create_rejects_invalid_thresholds()
    {
        Should.Throw<ArgumentOutOfRangeException>(() =>
            PriceAlert.Create(Guid.NewGuid(), Guid.NewGuid(), PriceAlertKind.Above, 0m, null, Now)
        );
        Should.Throw<ArgumentNullException>(() =>
            PriceAlert.Create(Guid.NewGuid(), Guid.NewGuid(), PriceAlertKind.PercentUp, 100m, null, Now)
        );
        Should.Throw<ArgumentOutOfRangeException>(() =>
            PriceAlert.Create(Guid.NewGuid(), Guid.NewGuid(), PriceAlertKind.PercentDown, 100m, 0m, Now)
        );
    }

    [Theory]
    [InlineData("above", PriceAlertKind.Above)]
    [InlineData("below", PriceAlertKind.Below)]
    [InlineData("percentUp", PriceAlertKind.PercentUp)]
    [InlineData("PERCENTDOWN", PriceAlertKind.PercentDown)]
    public void Kind_wire_names_round_trip(string wire, PriceAlertKind kind)
    {
        PriceAlertKindNames.Read(wire).ShouldBe(kind);
        PriceAlertKindNames.Write(kind).ShouldBeOneOf("above", "below", "percentUp", "percentDown");
    }

    [Fact]
    public void Unknown_kind_wire_name_is_rejected()
    {
        PriceAlertKindNames.Read("sideways").ShouldBeNull();
    }
}
