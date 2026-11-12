using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.Auth.Passkeys;

/// <summary>A passkey as listed in account security; the public key and credential id are never returned.</summary>
public sealed record PasskeyDto(Guid Id, string Label, DateTimeOffset CreatedAt, DateTimeOffset? LastUsedAt)
{
    public static PasskeyDto From(PasskeyCredential credential) =>
        new(credential.Id, credential.Label, credential.CreatedAt, credential.LastUsedAt);
}

/// <summary>Response of a successful passkey registration.</summary>
public sealed record PasskeyRegisteredDto(Guid Id, string Label, DateTimeOffset CreatedAt);

/// <summary>
/// Step 1 of passkey enrollment (SEC-007): returns WebAuthn credential-creation options for the signed-in
/// user. The challenge is kept server-side (3 minutes); <paramref name="Label"/> is remembered with it so
/// the verify step needs nothing but the browser's attestation response.
/// </summary>
public sealed record CreatePasskeyOptionsCommand(Guid UserId, string? Label = null)
    : ICommand<PasskeyCreationOptionsDto>;

internal sealed class CreatePasskeyOptionsValidator : AbstractValidator<CreatePasskeyOptionsCommand>
{
    public CreatePasskeyOptionsValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Label).MaximumLength(PasskeyCredential.LabelMaxLength);
    }
}

internal sealed class CreatePasskeyOptionsHandler(
    UserManager<User> userManager,
    IPasskeyCredentialRepository passkeys,
    IPasskeyCeremony ceremony
) : ICommandHandler<CreatePasskeyOptionsCommand, PasskeyCreationOptionsDto>
{
    public async Task<Result<PasskeyCreationOptionsDto>> Handle(
        CreatePasskeyOptionsCommand command,
        CancellationToken cancellationToken
    )
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var existing = await passkeys.ListForUserAsync(user.Id, cancellationToken);
        if (existing.Count >= PasskeyLimits.MaxCredentialsPerUser)
        {
            return IdentityErrors.PasskeyLimitReached;
        }

        return await ceremony.BeginRegistrationAsync(user, command.Label, cancellationToken);
    }
}

/// <summary>
/// Step 2 of passkey enrollment: verifies the browser's attestation (challenge, origin, algorithm,
/// credential-id uniqueness) and stores the credential. Called with a live access token, i.e. after the
/// password step of a session — no further re-authentication is required.
/// </summary>
public sealed record VerifyPasskeyRegistrationCommand(Guid UserId, PasskeyAttestationResponseDto AttestationResponse)
    : ICommand<PasskeyRegisteredDto>;

internal sealed class VerifyPasskeyRegistrationValidator : AbstractValidator<VerifyPasskeyRegistrationCommand>
{
    public VerifyPasskeyRegistrationValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.AttestationResponse)
            .NotNull()
            .ChildRules(r =>
            {
                r.RuleFor(a => a.RawId).NotEmpty();
                r.RuleFor(a => a.Response)
                    .NotNull()
                    .ChildRules(d =>
                    {
                        d.RuleFor(x => x.AttestationObject).NotEmpty();
                        d.RuleFor(x => x.ClientDataJSON).NotEmpty();
                    });
            });
    }
}

internal sealed class VerifyPasskeyRegistrationHandler(
    UserManager<User> userManager,
    IPasskeyCredentialRepository passkeys,
    IPasskeyCeremony ceremony,
    TimeProvider timeProvider
) : ICommandHandler<VerifyPasskeyRegistrationCommand, PasskeyRegisteredDto>
{
    public async Task<Result<PasskeyRegisteredDto>> Handle(
        VerifyPasskeyRegistrationCommand command,
        CancellationToken cancellationToken
    )
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var existing = await passkeys.ListForUserAsync(user.Id, cancellationToken);
        if (existing.Count >= PasskeyLimits.MaxCredentialsPerUser)
        {
            return IdentityErrors.PasskeyLimitReached;
        }

        var registration = await ceremony.CompleteRegistrationAsync(
            user,
            command.AttestationResponse,
            cancellationToken
        );
        if (registration.IsFailure)
        {
            return registration.Error;
        }

        var credential = PasskeyCredential.Create(
            user.Id,
            registration.Value.CredentialId,
            registration.Value.PublicKey,
            registration.Value.SignCount,
            registration.Value.Transports,
            registration.Value.Label,
            timeProvider.GetUtcNow()
        );

        passkeys.Add(credential);
        await passkeys.SaveChangesAsync(cancellationToken);

        return new PasskeyRegisteredDto(credential.Id, credential.Label, credential.CreatedAt);
    }
}

/// <summary>Enrollment limits shared by the options and verify steps.</summary>
public static class PasskeyLimits
{
    public const int MaxCredentialsPerUser = 10;
}
