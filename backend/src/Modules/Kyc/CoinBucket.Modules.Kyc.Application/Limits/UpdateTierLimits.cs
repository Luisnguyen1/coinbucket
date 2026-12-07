using System.Globalization;
using System.Text.Json;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Limits;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace CoinBucket.Modules.Kyc.Application.Limits;

/// <summary>One cap in an admin upsert. Null <see cref="MaxAmountUsd"/> means unlimited; 0 blocks the operation.</summary>
public sealed record TierLimitItem(string Tier, string Operation, string Period, string? MaxAmountUsd);

public sealed record UpdateTierLimitsCommand(
    Guid AdminUserId,
    IReadOnlyList<TierLimitItem> Limits,
    string Reason,
    string? IpAddress = null
) : ICommand<IReadOnlyList<TierLimitDto>>;

internal sealed class UpdateTierLimitsValidator : AbstractValidator<UpdateTierLimitsCommand>
{
    public UpdateTierLimitsValidator()
    {
        RuleFor(c => c.AdminUserId).NotEmpty();
        RuleFor(c => c.Reason).NotEmpty().Length(2, 500);
        RuleFor(c => c.Limits).NotEmpty().WithMessage("At least one limit must be provided.");

        RuleForEach(c => c.Limits)
            .ChildRules(item =>
            {
                item.RuleFor(i => i.Tier)
                    .Must(t => ParseTier(t) is not null)
                    .WithMessage("Tier must be one of: Tier0, Tier1, Tier2.");
                item.RuleFor(i => i.Operation)
                    .Must(o => KycLimitEvaluator.ParseOperation(o) is not null)
                    .WithMessage("Operation must be one of: Trade, Deposit, Withdrawal.");
                item.RuleFor(i => i.Period)
                    .Must(p => KycLimitEvaluator.ParsePeriod(p) is not null)
                    .WithMessage("Period must be 'Daily' or 'Monthly'.");
                item.RuleFor(i => i.MaxAmountUsd)
                    .Must(BeNonNegativeAmount)
                    .WithMessage("Amount must be a non-negative invariant decimal string, or null for unlimited.");
            });
    }

    public static Tier? ParseTier(string? value) =>
        (value ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "tier0" or "0" => Tier.Tier0,
            "tier1" or "1" => Tier.Tier1,
            "tier2" or "2" => Tier.Tier2,
            _ => null,
        };

    private static bool BeNonNegativeAmount(string? value)
    {
        if (value is null)
        {
            return true;
        }

        return decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed)
            && parsed >= 0m;
    }
}

/// <summary>
/// Upserts tier caps at runtime (KYC-003: configurable without deploy), enforces monotonic tiers and
/// Monthly ≥ Daily over the merged matrix and audits before/after with a mandatory reason.
/// </summary>
internal sealed class UpdateTierLimitsHandler(
    IKycDbContext db,
    IAuditLog auditLog,
    HybridCache cache,
    TimeProvider timeProvider
) : ICommandHandler<UpdateTierLimitsCommand, IReadOnlyList<TierLimitDto>>
{
    private static readonly string[] CacheTags = ["kyc-limits"];

    public async Task<Result<IReadOnlyList<TierLimitDto>>> Handle(
        UpdateTierLimitsCommand command,
        CancellationToken cancellationToken
    )
    {
        var existing = await db.TierLimits.ToListAsync(cancellationToken);
        var byKey = existing.ToDictionary(l => (l.Tier, l.Operation, l.Period));
        var before = existing.ToDictionary(
            l => Key(l.Tier, l.Operation, l.Period),
            l => l.MaxAmountUsd,
            StringComparer.Ordinal
        );

        var merged = new Dictionary<(Tier Tier, LimitOperation Operation, LimitPeriod Period), decimal?>();
        foreach (var row in existing)
        {
            merged[(row.Tier, row.Operation, row.Period)] = row.MaxAmountUsd;
        }

        var now = timeProvider.GetUtcNow();
        var touched = new List<(Tier Tier, LimitOperation Operation, LimitPeriod Period, decimal? Amount)>();
        foreach (var item in command.Limits)
        {
            var tier = UpdateTierLimitsValidator.ParseTier(item.Tier);
            var operation = KycLimitEvaluator.ParseOperation(item.Operation);
            var period = KycLimitEvaluator.ParsePeriod(item.Period);
            if (tier is null || operation is null || period is null || !TryAmount(item.MaxAmountUsd, out var amount))
            {
                return Invalid("limits", "Every limit needs a valid tier, operation, period and amount.");
            }

            merged[(tier.Value, operation.Value, period.Value)] = amount;
            touched.Add((tier.Value, operation.Value, period.Value, amount));
        }

        if (ValidateMatrix(merged) is { } violation)
        {
            return Invalid("limits", violation);
        }

        foreach (var (tier, operation, period, amount) in touched)
        {
            if (byKey.TryGetValue((tier, operation, period), out var row))
            {
                row.Update(amount, now, command.AdminUserId);
            }
            else
            {
                db.TierLimits.Add(TierLimit.Create(tier, operation, period, amount, now, command.AdminUserId));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(CacheTags, cancellationToken);

        var afterRows = await db
            .TierLimits.AsNoTracking()
            .OrderBy(l => l.Tier)
            .ThenBy(l => l.Operation)
            .ThenBy(l => l.Period)
            .ToListAsync(cancellationToken);

        await auditLog.AppendAsync(
            new AuditEntryInput(
                "kyc.limits.updated",
                AuditActorType.Admin,
                command.AdminUserId,
                "KycLimits",
                null,
                command.IpAddress,
                null,
                JsonSerializer.Serialize(new { before }),
                JsonSerializer.Serialize(
                    new
                    {
                        after = afterRows.ToDictionary(
                            l => Key(l.Tier, l.Operation, l.Period),
                            l => l.MaxAmountUsd,
                            StringComparer.Ordinal
                        ),
                        reason = command.Reason.Trim(),
                    }
                )
            ),
            cancellationToken
        );

        return Result.Success<IReadOnlyList<TierLimitDto>>(
            afterRows
                .Select(l => new TierLimitDto(
                    l.Tier.ToString(),
                    l.Operation.ToString(),
                    l.Period.ToString(),
                    Money(l.MaxAmountUsd),
                    l.UpdatedAt,
                    l.UpdatedBy
                ))
                .ToList()
        );
    }

    private static Result<IReadOnlyList<TierLimitDto>> Invalid(string key, string message) =>
        new ValidationError(new Dictionary<string, string[]> { [key] = [message] });

    private static bool TryAmount(string? value, out decimal? amount)
    {
        if (value is null)
        {
            amount = null;
            return true;
        }

        if (
            decimal.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed)
            && parsed >= 0m
        )
        {
            amount = parsed;
            return true;
        }

        amount = null;
        return false;
    }

    private static string? ValidateMatrix(
        IReadOnlyDictionary<(Tier Tier, LimitOperation Operation, LimitPeriod Period), decimal?> matrix
    )
    {
        foreach (var operation in Enum.GetValues<LimitOperation>())
        {
            foreach (var period in Enum.GetValues<LimitPeriod>())
            {
                var tier0 = Value(matrix, Tier.Tier0, operation, period);
                var tier1 = Value(matrix, Tier.Tier1, operation, period);
                var tier2 = Value(matrix, Tier.Tier2, operation, period);
                if (tier0 > tier1 || tier1 > tier2)
                {
                    return $"A higher tier cannot have a lower {operation} {period} limit.";
                }
            }
        }

        foreach (var tier in Enum.GetValues<Tier>())
        {
            foreach (var operation in Enum.GetValues<LimitOperation>())
            {
                var daily = Value(matrix, tier, operation, LimitPeriod.Daily);
                var monthly = Value(matrix, tier, operation, LimitPeriod.Monthly);
                if (monthly < daily)
                {
                    return $"The monthly {operation} limit for {tier} must be at least the daily limit.";
                }
            }
        }

        return null;
    }

    /// <summary>Null means unlimited, which is higher than every finite cap.</summary>
    private static decimal Value(
        IReadOnlyDictionary<(Tier Tier, LimitOperation Operation, LimitPeriod Period), decimal?> matrix,
        Tier tier,
        LimitOperation operation,
        LimitPeriod period
    ) => matrix.GetValueOrDefault((tier, operation, period)) ?? decimal.MaxValue;

    private static string Key(Tier tier, LimitOperation operation, LimitPeriod period) =>
        $"{tier}:{operation}:{period}";

    private static string? Money(decimal? value) =>
        value is { } amount ? amount.ToString("0.############################", CultureInfo.InvariantCulture) : null;
}
