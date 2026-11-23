using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Auth.Passkeys;
using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Abstractions;

/// <summary>Challenge-store purposes. An options payload can only be consumed by the flow that created it.</summary>
public static class PasskeyCeremonyPurposes
{
    public const string Registration = "register";
    public const string SecondFactorLogin = "login2fa";
    public const string PasswordlessLogin = "passwordless";
}

public interface IPasskeyCredentialRepository
{
    Task<PasskeyCredential?> GetAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    /// <summary>Active (non-revoked) credential by authenticator credential id.</summary>
    Task<PasskeyCredential?> GetByCredentialIdAsync(byte[] credentialId, CancellationToken cancellationToken);

    /// <summary>Active (non-revoked) credentials for the user, newest first.</summary>
    Task<IReadOnlyList<PasskeyCredential>> ListForUserAsync(Guid userId, CancellationToken cancellationToken);

    void Add(PasskeyCredential credential);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>A credential that passed WebAuthn verification at registration, ready to persist.</summary>
public sealed record NewPasskeyRegistration(
    byte[] CredentialId,
    byte[] PublicKey,
    uint SignCount,
    string[] Transports,
    string Label
);

/// <summary>
/// A verified assertion: the stored credential, the freshly reported signature counter, and whether the
/// counter regressed (cloned authenticator suspicion — callers must revoke and alert; the signature is
/// then deliberately not even checked).
/// </summary>
public sealed record VerifiedPasskeyAssertion(PasskeyCredential Credential, uint NewSignCount, bool CloneSuspected);

/// <summary>
/// Runs the WebAuthn ceremonies (SEC-007): generates challenges, keeps them server-side for a few
/// minutes keyed by the challenge itself, and verifies attestation/assertion responses. Implemented in
/// Infrastructure on top of the Fido2 library; every expected failure surfaces as a
/// <see cref="IdentityErrors"/> result instead of an exception.
/// </summary>
public interface IPasskeyCeremony
{
    /// <summary>Begins registration for an authenticated user; excludes the user's existing credentials.</summary>
    Task<Result<PasskeyCreationOptionsDto>> BeginRegistrationAsync(
        User user,
        string? label,
        CancellationToken cancellationToken
    );

    /// <summary>Verifies the browser's attestation and returns the credential material to store.</summary>
    Task<Result<NewPasskeyRegistration>> CompleteRegistrationAsync(
        User user,
        PasskeyAttestationResponseDto attestation,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Begins an assertion. With a user: their credentials are allow-listed (second-factor flow). Without:
    /// discoverable credentials (usernameless passkey flow).
    /// </summary>
    Task<Result<PasskeyAssertionOptionsDto>> BeginAssertionAsync(
        string purpose,
        User? user,
        CancellationToken cancellationToken
    );

    /// <summary>Verifies the browser's assertion against the stored challenge and the credential's public key.</summary>
    Task<Result<VerifiedPasskeyAssertion>> CompleteAssertionAsync(
        string purpose,
        PasskeyAssertionResponseDto assertion,
        CancellationToken cancellationToken
    );
}
