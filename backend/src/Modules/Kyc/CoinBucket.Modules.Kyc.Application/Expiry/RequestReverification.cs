using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Expiry;

/// <summary>
/// Compliance requests a user to re-verify a tier (KYC-005). The tier's expiry is shortened to a grace
/// window and an expiring-soon event is published immediately so Notifications can email the user.
/// </summary>
public sealed record RequestReverificationCommand(
    Guid UserId,
    KycTier Tier,
    string Reason,
    Guid ActorId,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand;

internal sealed class RequestReverificationValidator : AbstractValidator<RequestReverificationCommand>
{
    public RequestReverificationValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.ActorId).NotEmpty();
        RuleFor(c => c.Tier).IsInEnum().Must(t => t != KycTier.Tier0);
        RuleFor(c => c.Reason).NotEmpty().Length(10, 500);
    }
}

internal sealed class RequestReverificationHandler(
    IKycDbContext db,
    IAuditLog auditLog,
    IEventBus eventBus,
    KycRecheckOptions options,
    TimeProvider timeProvider
) : ICommandHandler<RequestReverificationCommand>
{
    public async Task<Result> Handle(RequestReverificationCommand command, CancellationToken cancellationToken)
    {
        var tier = command.Tier.ToDomain();
        var applicant = await db.Applicants.SingleOrDefaultAsync(a => a.UserId == command.UserId, cancellationToken);
        if (applicant is null)
        {
            return KycErrors.ApplicantNotFound;
        }

        var verification = await db
            .Verifications.Where(v =>
                v.ApplicantId == applicant.Id && v.TargetTier == tier && v.Status == VerificationStatus.Approved
            )
            .OrderByDescending(v => v.DecidedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (verification is null || applicant.CurrentTier < tier)
        {
            return KycErrors.InvalidStatusTransition;
        }

        var now = timeProvider.GetUtcNow();
        var expiresAt = now.AddDays(options.GracePeriodDays);
        verification.SetExpiry(expiresAt, now);
        // Keep applicant expiry aligned with the verification being rechecked.
        if (applicant.CurrentTier == tier)
        {
            applicant.SetTierExpiry(expiresAt, now);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return KycErrors.ConcurrentUpdate;
        }

        await auditLog.AppendAsync(
            new AuditEntryInput(
                KycAuditActions.ReverificationRequested,
                AuditActorType.Admin,
                command.ActorId,
                "KycApplicant",
                applicant.UserId,
                command.IpAddress,
                command.UserAgent,
                null,
                $"{{\"tier\":\"{tier}\",\"expiresAt\":\"{expiresAt:O}\",\"reason\":\"{Escape(command.Reason)}\"}}"
            ),
            cancellationToken
        );

        await eventBus.PublishAsync(
            new KycVerificationExpiringIntegrationEvent(
                Guid.CreateVersion7(),
                now,
                applicant.UserId,
                verification.Id,
                command.Tier,
                expiresAt,
                Math.Max(0, (int)Math.Ceiling((expiresAt - now).TotalDays))
            ),
            cancellationToken
        );

        return Result.Success();
    }

    private static string Escape(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");
}
