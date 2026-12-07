using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Verifications;

/// <summary>Response for both starting a verification and refreshing its SDK token (KYC-002).</summary>
public sealed record StartVerificationResult(
    Guid VerificationId,
    string Provider,
    string LevelName,
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    bool Created
);

public sealed record StartVerificationCommand(
    Guid UserId,
    KycTier TargetTier,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand<StartVerificationResult>;

internal sealed class StartVerificationValidator : AbstractValidator<StartVerificationCommand>
{
    public StartVerificationValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.TargetTier)
            .IsInEnum()
            .Must(tier => tier != KycTier.Tier0)
            .WithMessage("Tier 0 is granted by email verification; request Tier1 or Tier2.");
        RuleFor(c => c.IpAddress).MaximumLength(64);
        RuleFor(c => c.UserAgent).MaximumLength(512);
    }
}

/// <summary>
/// Starts a provider verification, or returns a fresh SDK token for the active one (KYC-002). The
/// applicant is created at the provider on first use. The provider applicant id belongs to the user,
/// never to the request body.
/// </summary>
internal sealed class StartVerificationHandler(
    IKycDbContext db,
    IKycProvider provider,
    KycProviderLevels levels,
    IAuditLog auditLog,
    TimeProvider timeProvider
) : ICommandHandler<StartVerificationCommand, StartVerificationResult>
{
    public async Task<Result<StartVerificationResult>> Handle(
        StartVerificationCommand command,
        CancellationToken cancellationToken
    )
    {
        var tier = command.TargetTier.ToDomain();
        var now = timeProvider.GetUtcNow();

        var applicant = await db.Applicants.SingleOrDefaultAsync(
            a => a.UserId == command.UserId,
            cancellationToken
        );
        if (applicant is null)
        {
            applicant = KycApplicant.Create(command.UserId, now);
            db.Applicants.Add(applicant);
        }

        var reverificationWindow =
            applicant.CurrentTier == tier
            && applicant.TierExpiresAt is { } expiresAt
            && expiresAt <= now.AddDays(30);

        if (applicant.CurrentTier > tier || (applicant.CurrentTier == tier && !reverificationWindow))
        {
            return KycErrors.TierAlreadyGranted;
        }

        var prerequisite = applicant.EnsureTierPrerequisite(tier);
        if (prerequisite.IsFailure)
        {
            return prerequisite.Error;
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

        var active = await db
            .Verifications.Where(v =>
                v.ApplicantId == applicant.Id
                && v.TargetTier == tier
                && (
                    v.Status == VerificationStatus.Initiated
                    || v.Status == VerificationStatus.Pending
                    || v.Status == VerificationStatus.InReview
                    || v.Status == VerificationStatus.ResubmissionRequested
                )
            )
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        // Idempotent: re-requesting an active tier only issues a new SDK token.
        if (active is not null)
        {
            var refreshed = await provider.CreateAccessTokenAsync(
                command.UserId,
                active.ProviderLevelName,
                cancellationToken
            );
            return refreshed.IsFailure
                ? refreshed.Error
                : new StartVerificationResult(
                    active.Id,
                    active.Provider,
                    active.ProviderLevelName,
                    refreshed.Value.Token,
                    refreshed.Value.ExpiresAt,
                    false
                );
        }

        if (applicant.ProviderApplicantId is null)
        {
            var created = await provider.CreateApplicantAsync(command.UserId, levelName, cancellationToken);
            if (created.IsFailure)
            {
                return created.Error;
            }

            var assigned = applicant.SetProviderApplicantId(created.Value.Id, now);
            if (assigned.IsFailure)
            {
                return assigned.Error;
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
                $"{{\"tier\":\"{tier}\",\"provider\":\"{provider.Name}\",\"level\":\"{levelName}\",\"verificationId\":\"{verification.Id}\"}}"
            ),
            cancellationToken
        );

        var token = await provider.CreateAccessTokenAsync(command.UserId, levelName, cancellationToken);
        return token.IsFailure
            ? token.Error
            : new StartVerificationResult(
                verification.Id,
                verification.Provider,
                verification.ProviderLevelName,
                token.Value.Token,
                token.Value.ExpiresAt,
                true
            );
    }
}
