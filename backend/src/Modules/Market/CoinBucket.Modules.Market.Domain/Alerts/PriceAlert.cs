using CoinBucket.BuildingBlocks.Domain;

namespace CoinBucket.Modules.Market.Domain.Alerts;

/// <summary>The condition an alert watches for (GRW-001). Wire names: "above", "below", "percentUp", "percentDown".</summary>
public enum PriceAlertKind
{
    /// <summary>Price rises to or above <see cref="PriceAlert.ThresholdValue"/> USD.</summary>
    Above = 0,

    /// <summary>Price falls to or below <see cref="PriceAlert.ThresholdValue"/> USD.</summary>
    Below = 1,

    /// <summary>Price rises <see cref="PriceAlert.ThresholdPct"/>% or more above <see cref="PriceAlert.ThresholdValue"/> (the price at creation).</summary>
    PercentUp = 2,

    /// <summary>Price falls <see cref="PriceAlert.ThresholdPct"/>% or more below <see cref="PriceAlert.ThresholdValue"/> (the price at creation).</summary>
    PercentDown = 3,
}

/// <summary>Wire names of <see cref="PriceAlertKind"/> used by the API.</summary>
public static class PriceAlertKindNames
{
    public static string Write(PriceAlertKind kind) =>
        kind switch
        {
            PriceAlertKind.Above => "above",
            PriceAlertKind.Below => "below",
            PriceAlertKind.PercentUp => "percentUp",
            PriceAlertKind.PercentDown => "percentDown",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

    public static PriceAlertKind? Read(string? text) =>
        text?.Trim().ToLowerInvariant() switch
        {
            "above" => PriceAlertKind.Above,
            "below" => PriceAlertKind.Below,
            "percentup" => PriceAlertKind.PercentUp,
            "percentdown" => PriceAlertKind.PercentDown,
            _ => null,
        };
}

public enum PriceAlertStatus
{
    Active = 0,
    Triggered = 1,
    Canceled = 2,
}

/// <summary>
/// A user's price alert on one coin (GRW-001), evaluated after every market data sync batch.
/// <see cref="UserId"/> references an Identity user by id only (no cross-schema foreign key);
/// <see cref="CoinId"/> references <c>market.coins</c>.
/// </summary>
public sealed class PriceAlert : Entity<Guid>
{
    public const int MaxActivePerUser = 25;

    // Required by EF Core.
    private PriceAlert() { }

    private PriceAlert(Guid id, Guid userId, Guid coinId, PriceAlertKind kind, DateTimeOffset createdAt)
        : base(id)
    {
        UserId = userId;
        CoinId = coinId;
        Kind = kind;
        Status = PriceAlertStatus.Active;
        CreatedAt = createdAt;
    }

    public Guid UserId { get; private set; }

    public Guid CoinId { get; private set; }

    public PriceAlertKind Kind { get; private set; }

    /// <summary>
    /// For Above/Below: the trigger price in USD. For PercentUp/PercentDown: the reference price in USD
    /// captured at creation, so the percent move is measured from when the alert was set.
    /// </summary>
    public decimal ThresholdValue { get; private set; }

    /// <summary>Percent threshold for PercentUp/PercentDown; null for Above/Below.</summary>
    public decimal? ThresholdPct { get; private set; }

    public PriceAlertStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? TriggeredAt { get; private set; }

    /// <summary>The price that satisfied the condition, captured when the alert fired.</summary>
    public decimal? TriggerPrice { get; private set; }

    public static PriceAlert Create(
        Guid userId,
        Guid coinId,
        PriceAlertKind kind,
        decimal thresholdValue,
        decimal? thresholdPct,
        DateTimeOffset createdAt
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(thresholdValue);
        if (kind is PriceAlertKind.PercentUp or PriceAlertKind.PercentDown)
        {
            ArgumentNullException.ThrowIfNull(thresholdPct);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(thresholdPct.Value);
        }

        return new PriceAlert(Guid.CreateVersion7(), userId, coinId, kind, createdAt)
        {
            ThresholdValue = thresholdValue,
            ThresholdPct = thresholdPct,
        };
    }

    /// <summary>Whether the current price satisfies the alert's condition.</summary>
    public bool IsConditionMet(decimal priceUsd) =>
        Kind switch
        {
            PriceAlertKind.Above => priceUsd >= ThresholdValue,
            PriceAlertKind.Below => priceUsd <= ThresholdValue,
            PriceAlertKind.PercentUp => ChangePct(priceUsd) >= ThresholdPct,
            PriceAlertKind.PercentDown => -ChangePct(priceUsd) >= ThresholdPct,
            _ => false,
        };

    /// <summary>Signed percent change of <paramref name="priceUsd"/> vs the reference price.</summary>
    public decimal ChangePct(decimal priceUsd) =>
        ThresholdValue == 0m ? 0m : (priceUsd - ThresholdValue) / ThresholdValue * 100m;

    /// <summary>Terminal transition; a triggered alert never re-fires.</summary>
    public void MarkTriggered(DateTimeOffset at, decimal priceUsd)
    {
        if (Status != PriceAlertStatus.Active)
        {
            return;
        }

        Status = PriceAlertStatus.Triggered;
        TriggeredAt = at;
        TriggerPrice = priceUsd;
    }

    /// <summary>Terminal transition used by DELETE; idempotent.</summary>
    public void Cancel(DateTimeOffset at)
    {
        if (Status != PriceAlertStatus.Active)
        {
            return;
        }

        Status = PriceAlertStatus.Canceled;
        TriggeredAt = null;
        TriggerPrice = null;
        CanceledAt = at;
    }

    public DateTimeOffset? CanceledAt { get; private set; }
}
