using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Profiles;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Profiles;

public sealed record SubmitKycCommand(Guid UserId, int Tier, string? IpAddress = null, string? UserAgent = null)
    : ICommand<KycProfileDto>;

internal sealed class SubmitKycValidator : AbstractValidator<SubmitKycCommand>
{
    public SubmitKycValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Tier)
            .Must(t => t is (int)KycTier.Tier1 or (int)KycTier.Tier2)
            .WithMessage(
                "Tier must be 1 (identity) or 2 (address + proof of funds); tier 0 is granted by email verification."
            );
        RuleFor(c => c.IpAddress).MaximumLength(64);
        RuleFor(c => c.UserAgent).MaximumLength(512);
    }
}

/// <summary>
/// Starts (or re-starts) a verification application (KYC-001/002): creates the provider applicant,
/// moves the profile to Pending, audits the submission and notifies other modules. Re-submission after
/// rejection/expiry is allowed; upgrading an Approved profile to a higher tier restarts the flow.
/// </summary>
internal sealed class SubmitKycHandler(
    IKycDbContext db,
    IKycProvider provider,
    IAuditLog auditLog,
    IEventBus eventBus,
    TimeProvider timeProvider
) : ICommandHandler<SubmitKycCommand, KycProfileDto>
{
    public async Task<Result<KycProfileDto>> Handle(SubmitKycCommand command, CancellationToken cancellationToken)
    {
        var tier = (KycTier)command.Tier;
        var profile = await db.KycProfiles.SingleOrDefaultAsync(p => p.UserId == command.UserId, cancellationToken);

        if (profile is not null)
        {
            if (profile.Status is KycStatus.Pending or KycStatus.InReview)
            {
                return KycErrors.AlreadyInProgress;
            }

            if (profile.Status == KycStatus.Approved && profile.Tier >= tier)
            {
                return KycErrors.AlreadyAtTier;
            }
        }

        var reference = await provider.CreateApplicantAsync(command.UserId, tier, cancellationToken);
        var now = timeProvider.GetUtcNow();

        if (profile is null)
        {
            profile = KycProfile.Create(command.UserId, tier, reference, now);
            db.KycProfiles.Add(profile);
        }
        else
        {
            profile.Submit(tier, reference, now);
        }

        await db.SaveChangesAsync(cancellationToken);

        await auditLog.AppendAsync(
            new AuditEntryInput(
                "Kyc.Submitted",
                AuditActorType.User,
                command.UserId,
                "KycProfile",
                command.UserId,
                command.IpAddress,
                command.UserAgent,
                null,
                $"{{\"tier\":{command.Tier},\"providerReference\":\"{reference}\"}}"
            ),
            cancellationToken
        );

        await eventBus.PublishAsync(
            new KycStatusChangedIntegrationEvent(
                Guid.CreateVersion7(),
                now,
                command.UserId,
                command.Tier,
                KycStatus.Pending.ToWireForm(),
                null
            ),
            cancellationToken
        );

        return KycProfileDto.From(profile);
    }
}
