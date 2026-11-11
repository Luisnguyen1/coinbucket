using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Audit.Application.Abstractions;
using CoinBucket.Modules.Audit.Contracts;
using CoinBucket.Modules.Audit.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Audit.Application.Accounts;

public sealed record CloseAccountCommand(Guid UserId, string Password, string Confirmation) : ICommand<Guid>;

internal sealed class CloseAccountValidator : AbstractValidator<CloseAccountCommand>
{
    public CloseAccountValidator()
    {
        RuleFor(c => c.Password).NotEmpty();
        RuleFor(c => c.Confirmation).NotEmpty();
    }
}

/// <summary>
/// Closes (deletes-analog of) a user account (AUD-003). Legal retention forbids deleting the audit
/// trail, so closure pseudonymizes instead: a write-once tombstone maps the original user id to a fresh
/// anonymous id inside the audit schema, and <see cref="UserAccountClosedIntegrationEvent"/> tells every
/// other module to anonymize its own records in later waves (Identity handles it in a follow-up).
/// </summary>
internal sealed class CloseAccountHandler(
    IAuditDbContext db,
    IAccountPasswordVerifier passwordVerifier,
    IAuditLog auditLog,
    IEventBus eventBus,
    TimeProvider timeProvider
) : ICommandHandler<CloseAccountCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CloseAccountCommand command, CancellationToken cancellationToken)
    {
        if (!string.Equals(command.Confirmation.Trim(), AccountClosure.ConfirmationText, StringComparison.Ordinal))
        {
            return AuditErrors.InvalidConfirmationText;
        }

        if (!await passwordVerifier.VerifyAsync(command.UserId, command.Password, cancellationToken))
        {
            // Either wrong password or the verifier is not wired yet; the message stays deliberately generic.
            return AuditErrors.PasswordMismatch;
        }

        if (await db.UserAnonymizations.AnyAsync(u => u.OriginalUserId == command.UserId, cancellationToken))
        {
            return AuditErrors.AccountAlreadyClosed;
        }

        var now = timeProvider.GetUtcNow();
        var anonymization = Domain.Users.UserAnonymization.Create(command.UserId, Guid.CreateVersion7(), now);
        db.UserAnonymizations.Add(anonymization);
        await db.SaveChangesAsync(cancellationToken);

        // The closure itself is an audited security action (audited after the tombstone is durable).
        await auditLog.AppendAsync(
            new AuditEntryInput(
                "Audit.AccountClosed",
                AuditActorType.User,
                command.UserId,
                "User",
                command.UserId,
                null,
                null,
                null,
                $"{{\"anonymousId\":\"{anonymization.AnonymousId}\"}}"
            ),
            cancellationToken
        );

        await eventBus.PublishAsync(
            new UserAccountClosedIntegrationEvent(
                Guid.CreateVersion7(),
                now,
                command.UserId,
                anonymization.AnonymousId,
                anonymization.ClosedAt
            ),
            cancellationToken
        );

        return anonymization.AnonymousId;
    }
}
