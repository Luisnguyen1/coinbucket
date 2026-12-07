using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Application.Webhooks;
using CoinBucket.Modules.Kyc.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Simulate;

/// <summary>
/// Dev/test endpoint backing (KYC-002): sets the simulated provider's outcome for an applicant and runs
/// the production webhook path (same <see cref="KycOutcomeProcessor"/>). Only reachable when
/// <c>Kyc:Provider</c> is <c>Simulated</c>; the endpoint enforces that the caller owns the reference.
/// </summary>
public sealed record SimulateKycDecisionCommand(Guid UserId, string ProviderReference, string Outcome, string? Reason)
    : ICommand<KycProfileDto>;

internal sealed class SimulateKycDecisionValidator : AbstractValidator<SimulateKycDecisionCommand>
{
    public SimulateKycDecisionValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.ProviderReference).NotEmpty().MaximumLength(128);
        RuleFor(c => c.Outcome).NotEmpty().MaximumLength(32);
        RuleFor(c => c.Reason).MaximumLength(1024);
    }
}

internal sealed class SimulateKycDecisionHandler(IKycDbContext db, KycOutcomeProcessor processor)
    : ICommandHandler<SimulateKycDecisionCommand, KycProfileDto>
{
    public async Task<Result<KycProfileDto>> Handle(
        SimulateKycDecisionCommand command,
        CancellationToken cancellationToken
    )
    {
        var applicant = await db.Applicants.SingleOrDefaultAsync(
            a => a.UserId == command.UserId && a.ProviderApplicantId == command.ProviderReference,
            cancellationToken
        );
        if (applicant is null)
        {
            return KycErrors.NotApplicantReference;
        }

        var outcome = KycWebhookSigner.ParseOutcome(command.Outcome);
        if (outcome == KycProviderOutcome.Init)
        {
            return Error.Failure("Kyc.InvalidOutcome", "Outcome must be one of: approved, rejected, review.");
        }

        // Fresh event id per simulation: the provider would send a new event for every decision.
        var eventId = $"sim-{Guid.CreateVersion7():N}";
        var processed = await processor.ProcessAsync(
            eventId,
            command.ProviderReference,
            outcome,
            command.Reason,
            null,
            cancellationToken
        );
        if (processed.IsFailure)
        {
            return processed.Error;
        }

        var latest = await db
            .Verifications.AsNoTracking()
            .Where(v => v.ApplicantId == applicant.Id)
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        return KycProfileDto.From(applicant, latest);
    }
}
