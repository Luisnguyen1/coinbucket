using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Verifications;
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
            .Must(t => t is (int)Tier.Tier1 or (int)Tier.Tier2)
            .WithMessage(
                "Tier must be 1 (identity) or 2 (address + proof of funds); tier 0 is granted by email verification."
            );
        RuleFor(c => c.IpAddress).MaximumLength(64);
        RuleFor(c => c.UserAgent).MaximumLength(512);
    }
}

/// <summary>
/// Legacy start-verification handler behind POST /api/kyc/submit (KYC-001/002). Creates the provider
/// applicant on first use, opens an Initiated verification and audits the start. The KYC-002 endpoints
/// add access tokens on top of the same model.
/// </summary>
internal sealed class SubmitKycHandler(
    IKycDbContext db,
    IKycProvider provider,
    KycProviderLevels levels,
    IAuditLog auditLog,
    TimeProvider timeProvider
) : ICommandHandler<SubmitKycCommand, KycProfileDto>
{
    public async Task<Result<KycProfileDto>> Handle(SubmitKycCommand command, CancellationToken cancellationToken)
    {
        var tier = (Tier)command.Tier;
        var applicant = await db.Applicants.SingleOrDefaultAsync(a => a.UserId == command.UserId, cancellationToken);

        var now = timeProvider.GetUtcNow();
        if (applicant is null)
        {
            applicant = KycApplicant.Create(command.UserId, now);
            db.Applicants.Add(applicant);
        }

        var prerequisite = applicant.EnsureTierPrerequisite(tier);
        if (prerequisite.IsFailure)
        {
            return prerequisite.Error;
        }

        var alreadyActive = await db.Verifications.AnyAsync(
            v =>
                v.ApplicantId == applicant.Id
                && v.TargetTier == tier
                && (
                    v.Status == VerificationStatus.Initiated
                    || v.Status == VerificationStatus.Pending
                    || v.Status == VerificationStatus.InReview
                    || v.Status == VerificationStatus.ResubmissionRequested
                ),
            cancellationToken
        );
        if (alreadyActive)
        {
            return KycErrors.VerificationAlreadyInProgress;
        }

        string levelName;
        try
        {
            levelName = levels.ForTier(tier);
        }
        catch (ArgumentOutOfRangeException)
        {
            return KycErrors.ProviderLevelNotConfigured;
        }

        if (string.IsNullOrWhiteSpace(levelName))
        {
            return KycErrors.ProviderLevelNotConfigured;
        }

        if (applicant.ProviderApplicantId is null)
        {
            var created = await provider.CreateApplicantAsync(command.UserId, levelName, cancellationToken);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var referenceResult = applicant.SetProviderApplicantId(created.Value.Id, now);
            if (referenceResult.IsFailure)
            {
                return referenceResult.Error;
            }
        }

        var verification = KycVerification.Create(
            applicant.Id,
            applicant.UserId,
            tier,
            provider.Name,
            levelName,
            now
        );
        db.Verifications.Add(verification);
        await db.SaveChangesAsync(cancellationToken);

        await auditLog.AppendAsync(
            new AuditEntryInput(
                KycAuditActions.VerificationStarted,
                AuditActorType.User,
                command.UserId,
                "KycVerification",
                applicant.UserId,
                command.IpAddress,
                command.UserAgent,
                null,
                $"{{\"tier\":\"{tier}\",\"provider\":\"{provider.Name}\",\"verificationId\":\"{verification.Id}\"}}"
            ),
            cancellationToken
        );

        return KycProfileDto.From(applicant, verification);
    }
}
