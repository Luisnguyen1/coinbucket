using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Application.Webhooks;
using FluentValidation;

namespace CoinBucket.Modules.Kyc.Application.Webhooks;

/// <summary>
/// Processes one verified provider webhook delivery (KYC-002). The endpoint has already validated the
/// HMAC signature; the handler enforces idempotency by event id and drives the verification transition
/// via <see cref="KycOutcomeProcessor"/>.
/// </summary>
public sealed record HandleKycWebhookCommand(KycWebhookPayload Payload) : ICommand;

internal sealed class HandleKycWebhookValidator : AbstractValidator<HandleKycWebhookCommand>
{
    public HandleKycWebhookValidator()
    {
        RuleFor(c => c.Payload.EventId).NotEmpty().MaximumLength(128);
        RuleFor(c => c.Payload.ProviderReference).NotEmpty().MaximumLength(128);
        RuleFor(c => c.Payload.Outcome).NotEmpty().MaximumLength(32);
        RuleFor(c => c.Payload.Reason).MaximumLength(1024);
    }
}

internal sealed class HandleKycWebhookHandler(KycOutcomeProcessor processor) : ICommandHandler<HandleKycWebhookCommand>
{
    public async Task<Result> Handle(HandleKycWebhookCommand command, CancellationToken cancellationToken) =>
        await processor.ProcessAsync(
            command.Payload.EventId,
            command.Payload.ProviderReference,
            KycWebhookSigner.ParseOutcome(command.Payload.Outcome),
            command.Payload.Reason,
            null,
            cancellationToken
        );
}
