using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain.Limits;
using CoinBucket.Modules.Kyc.Domain.Profiles;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Limits;

public sealed record KycLimitDto(string Tier, string Action, string Period, decimal LimitUsd);

public sealed record GetKycLimitsQuery : IQuery<IReadOnlyList<KycLimitDto>>;

internal sealed class GetKycLimitsHandler(IKycDbContext db)
    : IQueryHandler<GetKycLimitsQuery, IReadOnlyList<KycLimitDto>>
{
    public async Task<Result<IReadOnlyList<KycLimitDto>>> Handle(
        GetKycLimitsQuery query,
        CancellationToken cancellationToken
    )
    {
        var limits = await db
            .KycLimits.AsNoTracking()
            .OrderBy(l => l.Tier)
            .ThenBy(l => l.Action)
            .ThenBy(l => l.Period)
            .Select(l => new KycLimitDto(
                ((int)l.Tier).ToString(),
                l.Action.ToString().ToLowerInvariant(),
                l.Period.ToString().ToLowerInvariant(),
                l.LimitUsd
            ))
            .ToListAsync(cancellationToken);

        return limits;
    }
}

/// <summary>One cap in an upsert. Amounts are USD-equivalent; 0 blocks the action for that tier.</summary>
public sealed record KycLimitItem(int Tier, string Action, string Period, decimal LimitUsd);

public sealed record UpdateKycLimitsCommand(
    Guid AdminUserId,
    IReadOnlyList<KycLimitItem> Items,
    string? IpAddress = null
) : ICommand<IReadOnlyList<KycLimitDto>>;

internal sealed class UpdateKycLimitsValidator : AbstractValidator<UpdateKycLimitsCommand>
{
    public UpdateKycLimitsValidator()
    {
        RuleFor(c => c.AdminUserId).NotEmpty();
        RuleFor(c => c.Items).NotEmpty().WithMessage("At least one limit must be provided.");
        RuleForEach(c => c.Items)
            .ChildRules(item =>
            {
                item.RuleFor(i => i.Tier).InclusiveBetween(0, 2);
                item.RuleFor(i => i.Action)
                    .Must(a => KycLimitEvaluator.ParseAction(a ?? "") is not null)
                    .WithMessage("Action must be one of: trade, deposit, withdraw.");
                item.RuleFor(i => i.Period)
                    .Must(p =>
                        string.Equals(p, "daily", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(p, "monthly", StringComparison.OrdinalIgnoreCase)
                    )
                    .WithMessage("Period must be 'daily' or 'monthly'.");
                item.RuleFor(i => i.LimitUsd).GreaterThanOrEqualTo(0);
            });
    }
}

/// <summary>
/// Upserts tier caps at runtime (KYC-003: configurable without deploy). Every change is audited with
/// before/after JSON.
/// </summary>
internal sealed class UpdateKycLimitsHandler(IKycDbContext db, IAuditLog auditLog)
    : ICommandHandler<UpdateKycLimitsCommand, IReadOnlyList<KycLimitDto>>
{
    public async Task<Result<IReadOnlyList<KycLimitDto>>> Handle(
        UpdateKycLimitsCommand command,
        CancellationToken cancellationToken
    )
    {
        var before = await db
            .KycLimits.AsNoTracking()
            .ToDictionaryAsync(l => (l.Tier, l.Action, l.Period), l => l.LimitUsd, cancellationToken);

        foreach (var item in command.Items)
        {
            var tier = (KycTier)item.Tier;
            var action = KycLimitEvaluator.ParseAction(item.Action)!.Value;
            var period = ParsePeriod(item.Period);

            if (
                db.KycLimits.Local.FirstOrDefault(l => l.Tier == tier && l.Action == action && l.Period == period) is
                { } existing
            )
            {
                existing.Update(item.LimitUsd);
            }
            else
            {
                db.KycLimits.Add(KycLimit.Create(tier, action, period, item.LimitUsd));
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        var after = await db
            .KycLimits.AsNoTracking()
            .ToDictionaryAsync(l => (l.Tier, l.Action, l.Period), l => l.LimitUsd, cancellationToken);

        await auditLog.AppendAsync(
            new AuditEntryInput(
                "Kyc.LimitsUpdated",
                AuditActorType.Admin,
                command.AdminUserId,
                "KycLimits",
                null,
                command.IpAddress,
                null,
                JsonOf(before),
                JsonOf(after)
            ),
            cancellationToken
        );

        return after
            .OrderBy(kv => kv.Key.Tier)
            .ThenBy(kv => kv.Key.Action)
            .ThenBy(kv => kv.Key.Period)
            .Select(kv => new KycLimitDto(
                ((int)kv.Key.Tier).ToString(),
                kv.Key.Action.ToString().ToLowerInvariant(),
                kv.Key.Period.ToString().ToLowerInvariant(),
                kv.Value
            ))
            .ToList();
    }

    private static KycLimitPeriod ParsePeriod(string period) =>
        string.Equals(period, "monthly", StringComparison.OrdinalIgnoreCase)
            ? KycLimitPeriod.Monthly
            : KycLimitPeriod.Daily;

    private static string JsonOf(
        IReadOnlyDictionary<(KycTier Tier, KycLimitAction Action, KycLimitPeriod Period), decimal> limits
    ) =>
        "{"
        + string.Join(
            ",",
            limits.Select(kv =>
                $"\"{(int)kv.Key.Tier}:{kv.Key.Action.ToString().ToLowerInvariant()}:{kv.Key.Period.ToString().ToLowerInvariant()}\":{kv.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
            )
        )
        + "}";
}
