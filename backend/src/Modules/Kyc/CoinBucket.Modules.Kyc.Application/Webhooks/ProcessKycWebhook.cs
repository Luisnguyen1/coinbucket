using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Webhooks;
using FluentValidation;

namespace CoinBucket.Modules.Kyc.Application.Webhooks;

/// <summary>Processes one verified provider webhook delivery (KYC-002-BE2). The endpoint has already validated
/// the HMAC signature and parsed the payload; the handler enforces idempotency by event key and drives the
/// verification transition via <see cref="ProviderResultApplier"/>.</summary>
public sealed record ProcessKycWebhookCommand(KycWebhookEvent WebhookEvent) : ICommand;

internal sealed class ProcessKycWebhookValidator : AbstractValidator<ProcessKycWebhookCommand>
{
    public ProcessKycWebhookValidator()
    {
        RuleFor(c => c.WebhookEvent.EventKey).NotEmpty().MaximumLength(64);
        RuleFor(c => c.WebhookEvent.Provider).NotEmpty().MaximumLength(32);
        RuleFor(c => c.WebhookEvent.ProviderApplicantId).NotEmpty().MaximumLength(128);
    }
}

internal sealed class ProcessKycWebhookHandler(ProviderResultApplier applier) : ICommandHandler<ProcessKycWebhookCommand>
{
    public async Task<Result> Handle(ProcessKycWebhookCommand command, CancellationToken cancellationToken) =>
        await applier.ApplyAsync(command.WebhookEvent, cancellationToken);
}
