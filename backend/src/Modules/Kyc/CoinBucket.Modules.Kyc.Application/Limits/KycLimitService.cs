using System.Globalization;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Limits;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace CoinBucket.Modules.Kyc.Application.Limits;

/// <summary>Application surface of the KYC-003 limits feature, shared by the API and the admin handlers.</summary>
public interface IKycLimitService
{
    Task<LimitEvaluation> EvaluateAsync(
        Guid userId,
        LimitOperation operation,
        decimal amountUsd,
        CancellationToken cancellationToken = default
    );

    Task<Result> CheckAsync(
        Guid userId,
        LimitOperation operation,
        decimal amountUsd,
        CancellationToken cancellationToken = default
    );

    Task<Result> ConsumeAsync(
        Guid userId,
        LimitOperation operation,
        decimal amountUsd,
        string referenceId,
        CancellationToken cancellationToken = default
    );

    Task ReleaseAsync(string referenceId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<KycLimitUsageDto>> GetUsageAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TierLimitDto>> GetTierLimitsAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Reads caps through <see cref="HybridCache"/> (tag <c>kyc-limits</c>, cleared on every admin update) and
/// evaluates them against the user's rolling usage. Consumption delegates to the atomic usage store.
/// </summary>
internal sealed class KycLimitService(
    IKycDbContext db,
    ILimitUsageStore usageStore,
    HybridCache cache,
    TimeProvider timeProvider
) : IKycLimitService
{
    private const string CacheKey = "kyc:tier-limits";
    private static readonly string[] CacheTags = ["kyc-limits"];
    private static readonly HybridCacheEntryOptions CacheOptions = new() { Expiration = TimeSpan.FromMinutes(10) };

    private static readonly LimitOperation[] Operations =
    [
        LimitOperation.Trade,
        LimitOperation.Deposit,
        LimitOperation.Withdrawal,
    ];

    public async Task<LimitEvaluation> EvaluateAsync(
        Guid userId,
        LimitOperation operation,
        decimal amountUsd,
        CancellationToken cancellationToken = default
    )
    {
        var (tier, emailVerified) = await GetTierContextAsync(userId, cancellationToken);
        var caps = await GetCapsAsync(cancellationToken);
        var (dailyLimit, monthlyLimit) = ResolveCaps(caps, tier, operation, emailVerified);
        var (dailyUsed, monthlyUsed) = await GetCurrentUsageAsync(userId, operation, cancellationToken);

        return KycLimitEvaluator.Evaluate(tier, operation, amountUsd, dailyLimit, monthlyLimit, dailyUsed, monthlyUsed);
    }

    public async Task<Result> CheckAsync(
        Guid userId,
        LimitOperation operation,
        decimal amountUsd,
        CancellationToken cancellationToken = default
    )
    {
        var evaluation = await EvaluateAsync(userId, operation, amountUsd, cancellationToken);
        return evaluation.Error is null ? Result.Success() : evaluation.Error;
    }

    public async Task<Result> ConsumeAsync(
        Guid userId,
        LimitOperation operation,
        decimal amountUsd,
        string referenceId,
        CancellationToken cancellationToken = default
    )
    {
        if (amountUsd <= 0m)
        {
            return Error.Failure("Kyc.InvalidLimitAmount", "The limit amount must be greater than zero.");
        }

        var reference = referenceId?.Trim();
        if (string.IsNullOrEmpty(reference))
        {
            return Error.Failure("Kyc.InvalidLimitReference", "A reference id is required to consume a limit.");
        }

        if (reference.Length > LimitConsumption.ReferenceIdMaxLength)
        {
            return Error.Failure(
                "Kyc.InvalidLimitReference",
                $"The reference id cannot exceed {LimitConsumption.ReferenceIdMaxLength} characters."
            );
        }

        var (tier, emailVerified) = await GetTierContextAsync(userId, cancellationToken);
        var caps = await GetCapsAsync(cancellationToken);
        var (dailyLimit, monthlyLimit) = ResolveCaps(caps, tier, operation, emailVerified);

        if (dailyLimit == 0m || monthlyLimit == 0m)
        {
            return KycErrors.TierInsufficient;
        }

        var outcome = await usageStore.ConsumeAsync(
            userId,
            operation,
            amountUsd,
            reference,
            dailyLimit,
            monthlyLimit,
            timeProvider.GetUtcNow(),
            cancellationToken
        );

        return outcome.Status switch
        {
            LimitConsumeStatus.Consumed or LimitConsumeStatus.AlreadyConsumed => Result.Success(),
            _ => KycErrors.LimitExceeded(
                null,
                operation.ToString(),
                (outcome.Period ?? LimitPeriod.Daily).ToString().ToLowerInvariant()
            ),
        };
    }

    public Task ReleaseAsync(string referenceId, CancellationToken cancellationToken = default) =>
        string.IsNullOrWhiteSpace(referenceId)
            ? Task.CompletedTask
            : usageStore.ReleaseAsync(referenceId.Trim(), cancellationToken);

    public async Task<IReadOnlyList<KycLimitUsageDto>> GetUsageAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    )
    {
        var (tier, emailVerified) = await GetTierContextAsync(userId, cancellationToken);
        var caps = await GetCapsAsync(cancellationToken);

        var result = new List<KycLimitUsageDto>(Operations.Length * 2);
        foreach (var operation in Operations)
        {
            var (dailyLimit, monthlyLimit) = ResolveCaps(caps, tier, operation, emailVerified);
            var (dailyUsed, monthlyUsed) = await GetCurrentUsageAsync(userId, operation, cancellationToken);

            result.Add(
                new KycLimitUsageDto(
                    operation.ToString(),
                    LimitPeriod.Daily.ToString(),
                    Money(dailyLimit),
                    Money(dailyUsed) ?? "0",
                    Money(Remaining(dailyLimit, dailyUsed))
                )
            );
            result.Add(
                new KycLimitUsageDto(
                    operation.ToString(),
                    LimitPeriod.Monthly.ToString(),
                    Money(monthlyLimit),
                    Money(monthlyUsed) ?? "0",
                    Money(Remaining(monthlyLimit, monthlyUsed))
                )
            );
        }

        return result;
    }

    public async Task<IReadOnlyList<TierLimitDto>> GetTierLimitsAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db
            .TierLimits.AsNoTracking()
            .OrderBy(l => l.Tier)
            .ThenBy(l => l.Operation)
            .ThenBy(l => l.Period)
            .ToListAsync(cancellationToken);

        return rows.Select(l => new TierLimitDto(
                l.Tier.ToString(),
                l.Operation.ToString(),
                l.Period.ToString(),
                Money(l.MaxAmountUsd),
                l.UpdatedAt,
                l.UpdatedBy
            ))
            .ToList();
    }

    private static string? Money(decimal? value) =>
        value is { } amount ? amount.ToString("0.############################", CultureInfo.InvariantCulture) : null;

    private static decimal? Remaining(decimal? cap, decimal used) =>
        cap is { } max ? decimal.Max(0m, max - used) : null;

    private static string CacheKeyFor(Tier tier, LimitOperation operation, LimitPeriod period) =>
        $"{(int)tier}:{(int)operation}:{(int)period}";

    private async ValueTask<Dictionary<string, decimal?>> LoadCapsAsync(CancellationToken cancellationToken)
    {
        var rows = await db
            .TierLimits.AsNoTracking()
            .Select(l => new
            {
                l.Tier,
                l.Operation,
                l.Period,
                l.MaxAmountUsd,
            })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(
            r => CacheKeyFor(r.Tier, r.Operation, r.Period),
            r => r.MaxAmountUsd,
            StringComparer.Ordinal
        );
    }

    private async Task<Dictionary<string, decimal?>> GetCapsAsync(CancellationToken cancellationToken) =>
        await cache.GetOrCreateAsync(CacheKey, LoadCapsAsync, CacheOptions, CacheTags, cancellationToken);

    private static (decimal? Daily, decimal? Monthly) ResolveCaps(
        IReadOnlyDictionary<string, decimal?> caps,
        Tier tier,
        LimitOperation operation,
        bool emailVerified
    )
    {
        // KYC-003: an unverified email always behaves like a zero limit.
        if (!emailVerified)
        {
            return (0m, 0m);
        }

        caps.TryGetValue(CacheKeyFor(tier, operation, LimitPeriod.Daily), out var daily);
        caps.TryGetValue(CacheKeyFor(tier, operation, LimitPeriod.Monthly), out var monthly);
        return (daily, monthly);
    }

    private async Task<(Tier Tier, bool EmailVerified)> GetTierContextAsync(
        Guid userId,
        CancellationToken cancellationToken
    )
    {
        var applicant = await db
            .Applicants.AsNoTracking()
            .Where(a => a.UserId == userId)
            .Select(a => new { a.CurrentTier, a.EmailVerified })
            .SingleOrDefaultAsync(cancellationToken);

        return applicant is null ? (Tier.Tier0, false) : (applicant.CurrentTier, applicant.EmailVerified);
    }

    private async Task<(decimal Daily, decimal Monthly)> GetCurrentUsageAsync(
        Guid userId,
        LimitOperation operation,
        CancellationToken cancellationToken
    )
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var monthStart = new DateOnly(today.Year, today.Month, 1);

        var rows = await db
            .LimitUsages.AsNoTracking()
            .Where(u =>
                u.UserId == userId
                && u.Operation == operation
                && (
                    (u.Period == LimitPeriod.Daily && u.PeriodStart == today)
                    || (u.Period == LimitPeriod.Monthly && u.PeriodStart == monthStart)
                )
            )
            .Select(u => new { u.Period, u.UsedAmountUsd })
            .ToListAsync(cancellationToken);

        var daily = rows.FirstOrDefault(r => r.Period == LimitPeriod.Daily)?.UsedAmountUsd ?? 0m;
        var monthly = rows.FirstOrDefault(r => r.Period == LimitPeriod.Monthly)?.UsedAmountUsd ?? 0m;
        return (daily, monthly);
    }
}
