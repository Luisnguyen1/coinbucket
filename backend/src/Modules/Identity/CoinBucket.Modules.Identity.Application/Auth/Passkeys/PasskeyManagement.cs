using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.Passkeys;

public sealed record GetPasskeysQuery(Guid UserId) : IQuery<IReadOnlyList<PasskeyDto>>;

internal sealed class GetPasskeysValidator : AbstractValidator<GetPasskeysQuery>
{
    public GetPasskeysValidator()
    {
        RuleFor(q => q.UserId).NotEmpty();
    }
}

internal sealed class GetPasskeysHandler(IPasskeyCredentialRepository passkeys)
    : IQueryHandler<GetPasskeysQuery, IReadOnlyList<PasskeyDto>>
{
    public async Task<Result<IReadOnlyList<PasskeyDto>>> Handle(
        GetPasskeysQuery query,
        CancellationToken cancellationToken
    )
    {
        var credentials = await passkeys.ListForUserAsync(query.UserId, cancellationToken);
        return credentials.Select(PasskeyDto.From).ToList();
    }
}

/// <summary>
/// Removes a passkey. No password re-entry: the caller holds a live access token, which already proves
/// control of the account (mirrors API-key revocation). The removal is audit-logged and the user is
/// notified on the Security channel.
/// </summary>
public sealed record DeletePasskeyCommand(
    Guid UserId,
    Guid PasskeyId,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand;

internal sealed class DeletePasskeyValidator : AbstractValidator<DeletePasskeyCommand>
{
    public DeletePasskeyValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.PasskeyId).NotEmpty();
        RuleFor(c => c.IpAddress).MaximumLength(64);
        RuleFor(c => c.UserAgent).MaximumLength(512);
    }
}

internal sealed class DeletePasskeyHandler(
    UserManager<User> userManager,
    IPasskeyCredentialRepository passkeys,
    PasskeySecurityAlerter alerter,
    IAuditLog auditLog,
    TimeProvider timeProvider
) : ICommandHandler<DeletePasskeyCommand>
{
    public async Task<Result> Handle(DeletePasskeyCommand command, CancellationToken cancellationToken)
    {
        var credential = await passkeys.GetAsync(command.PasskeyId, command.UserId, cancellationToken);
        if (credential is null || credential.IsRevoked)
        {
            return IdentityErrors.PasskeyNotFound;
        }

        var now = timeProvider.GetUtcNow();
        var before = $$"""{"label":"{{credential.Label}}","revokedAt":null}""";

        credential.Revoke(now);
        await passkeys.SaveChangesAsync(cancellationToken);

        await auditLog.AppendAsync(
            new AuditEntryInput(
                "Identity.PasskeyRemoved",
                AuditActorType.User,
                command.UserId,
                "PasskeyCredential",
                credential.Id,
                command.IpAddress,
                command.UserAgent,
                before,
                $$"""{"label":"{{credential.Label}}","revokedAt":"{{now:O}}"}"""
            ),
            cancellationToken
        );

        // The token is revoked already, so a missing user just means no notification can be delivered.
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is not null)
        {
            await alerter.AlertCredentialRevokedAsync(
                user,
                credential,
                PasskeyRevocationReasons.RemovedByUser,
                cancellationToken
            );
        }

        return Result.Success();
    }
}
