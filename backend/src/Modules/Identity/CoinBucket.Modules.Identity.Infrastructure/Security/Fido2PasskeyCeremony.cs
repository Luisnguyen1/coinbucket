using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Auth.Passkeys;
using CoinBucket.Modules.Identity.Domain.Users;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

/// <summary>
/// WebAuthn ceremonies on top of the Fido2 library (SEC-007). Every binary wire field is base64url;
/// challenges are single-use server-side state in Redis. All expected failures are returned as
/// <see cref="IdentityErrors"/> results — library verification exceptions never escape.
/// </summary>
internal sealed partial class Fido2PasskeyCeremony(
    IFido2 fido2,
    IPasskeyChallengeStore challenges,
    IPasskeyCredentialRepository passkeys,
    IOptions<PasskeyOptions> options,
    ILogger<Fido2PasskeyCeremony> logger
) : IPasskeyCeremony
{
    private static readonly AuthenticatorSelection Selection = new()
    {
        // Preferred lets both platform authenticators (iCloud/Windows Hello) and security keys work;
        // discoverable credentials are preferred so the usernameless flow is possible.
        ResidentKey = ResidentKeyRequirement.Preferred,
        UserVerification = UserVerificationRequirement.Preferred,
    };

    public async Task<Result<PasskeyCreationOptionsDto>> BeginRegistrationAsync(
        User user,
        string? label,
        CancellationToken cancellationToken
    )
    {
        var existing = await passkeys.ListForUserAsync(user.Id, cancellationToken);
        var fidoOptions = fido2.RequestNewCredential(
            new RequestNewCredentialParams
            {
                User = ToFido2User(user),
                ExcludeCredentials = [.. existing.Select(c => new PublicKeyCredentialDescriptor(c.CredentialId))],
                PubKeyCredParams = [.. PubKeyCredParam.Defaults],
                AuthenticatorSelection = Selection,
                AttestationPreference = AttestationConveyancePreference.None,
            }
        );

        var timeToLive = TimeSpan.FromMinutes(options.Value.ChallengeTtlMinutes);
        fidoOptions.Timeout = (ulong)timeToLive.TotalMilliseconds;
        await SaveChallengeAsync(
            PasskeyCeremonyPurposes.Registration,
            fidoOptions.Challenge,
            new StoredPasskeyChallenge(fidoOptions.ToJson(), user.Id, label?.Trim()),
            timeToLive,
            cancellationToken
        );

        return ToCreationDto(fidoOptions);
    }

    public async Task<Result<NewPasskeyRegistration>> CompleteRegistrationAsync(
        User user,
        PasskeyAttestationResponseDto attestation,
        CancellationToken cancellationToken
    )
    {
        byte[] rawId;
        byte[] attestationObject;
        byte[] clientDataJson;
        try
        {
            rawId = PasskeyBase64Url.Decode(attestation.RawId);
            attestationObject = PasskeyBase64Url.Decode(attestation.Response.AttestationObject);
            clientDataJson = PasskeyBase64Url.Decode(attestation.Response.ClientDataJSON);
        }
        catch (FormatException)
        {
            return IdentityErrors.InvalidPasskeyChallenge;
        }

        var stored = await ConsumeChallengeAsync(
            PasskeyCeremonyPurposes.Registration,
            clientDataJson,
            cancellationToken
        );
        if (stored is null || stored.UserId != user.Id)
        {
            return IdentityErrors.InvalidPasskeyChallenge;
        }

        var transports = ParseTransports(attestation.Response.Transports);
        var rawResponse = new AuthenticatorAttestationRawResponse
        {
            Id = attestation.Id,
            RawId = rawId,
            Type = PublicKeyCredentialType.PublicKey,
            Response = new AuthenticatorAttestationRawResponse.AttestationResponse
            {
                AttestationObject = attestationObject,
                ClientDataJson = clientDataJson,
                Transports = transports,
            },
        };

        RegisteredPublicKeyCredential registered;
        try
        {
            registered = await fido2.MakeNewCredentialAsync(
                new MakeNewCredentialParams
                {
                    OriginalOptions = CredentialCreateOptions.FromJson(stored.OptionsJson),
                    AttestationResponse = rawResponse,
                    IsCredentialIdUniqueToUserCallback = async (args, ct) =>
                        (await passkeys.GetByCredentialIdAsync(args.CredentialId, ct)) is null,
                },
                cancellationToken
            );
        }
        catch (Fido2VerificationException)
        {
            return IdentityErrors.InvalidPasskeyAssertion;
        }
        catch (ArgumentException)
        {
            return IdentityErrors.InvalidPasskeyAssertion;
        }

        return new NewPasskeyRegistration(
            registered.Id,
            registered.PublicKey,
            registered.SignCount,
            [.. transports.Select(ToTransportString)],
            string.IsNullOrWhiteSpace(stored.Label) ? DefaultLabel : stored.Label!
        );
    }

    public async Task<Result<PasskeyAssertionOptionsDto>> BeginAssertionAsync(
        string purpose,
        User? user,
        CancellationToken cancellationToken
    )
    {
        var allowed = user is null ? [] : await passkeys.ListForUserAsync(user.Id, cancellationToken);
        var fidoOptions = fido2.GetAssertionOptions(
            new GetAssertionOptionsParams
            {
                AllowedCredentials = [.. allowed.Select(c => new PublicKeyCredentialDescriptor(c.CredentialId))],
                UserVerification = UserVerificationRequirement.Preferred,
            }
        );

        var timeToLive = TimeSpan.FromMinutes(options.Value.ChallengeTtlMinutes);
        fidoOptions.Timeout = (ulong)timeToLive.TotalMilliseconds;
        await SaveChallengeAsync(
            purpose,
            fidoOptions.Challenge,
            new StoredPasskeyChallenge(fidoOptions.ToJson(), user?.Id ?? Guid.Empty, null),
            timeToLive,
            cancellationToken
        );

        return ToAssertionDto(fidoOptions);
    }

    public async Task<Result<VerifiedPasskeyAssertion>> CompleteAssertionAsync(
        string purpose,
        PasskeyAssertionResponseDto assertion,
        CancellationToken cancellationToken
    )
    {
        byte[] rawId;
        byte[] authenticatorData;
        byte[] clientDataJson;
        byte[] signature;
        byte[]? userHandle = null;
        try
        {
            rawId = PasskeyBase64Url.Decode(assertion.RawId);
            authenticatorData = PasskeyBase64Url.Decode(assertion.Response.AuthenticatorData);
            clientDataJson = PasskeyBase64Url.Decode(assertion.Response.ClientDataJSON);
            signature = PasskeyBase64Url.Decode(assertion.Response.Signature);
            if (!string.IsNullOrEmpty(assertion.Response.UserHandle))
            {
                userHandle = PasskeyBase64Url.Decode(assertion.Response.UserHandle);
            }
        }
        catch (FormatException)
        {
            return IdentityErrors.InvalidPasskeyChallenge;
        }

        var stored = await ConsumeChallengeAsync(purpose, clientDataJson, cancellationToken);
        if (stored is null)
        {
            return IdentityErrors.InvalidPasskeyChallenge;
        }

        // A challenge scoped to a user (second-factor / known-email flow) must be answered with that user's credential.
        var credential = await passkeys.GetByCredentialIdAsync(rawId, cancellationToken);
        if (credential is null || (stored.UserId != Guid.Empty && credential.UserId != stored.UserId))
        {
            return IdentityErrors.InvalidPasskeyAssertion;
        }

        // Clone detection (WebAuthn §6.1.1): a non-increasing counter with both counters set means two
        // authenticators share the private key. Checked before signature verification so the caller
        // always gets the revoke-this-credential signal instead of a generic verification failure.
        var reportedSignCount = ReadSignCount(authenticatorData);
        if (credential.IsCloneSuspected(reportedSignCount))
        {
            return new VerifiedPasskeyAssertion(credential, reportedSignCount, CloneSuspected: true);
        }

        var handle = UserHandle(credential.UserId);
        var rawResponse = new AuthenticatorAssertionRawResponse
        {
            Id = assertion.Id,
            RawId = rawId,
            Type = PublicKeyCredentialType.PublicKey,
            Response = new AuthenticatorAssertionRawResponse.AssertionResponse
            {
                AuthenticatorData = authenticatorData,
                ClientDataJson = clientDataJson,
                Signature = signature,
                UserHandle = userHandle ?? [],
            },
        };

        VerifyAssertionResult verified;
        try
        {
            verified = await fido2.MakeAssertionAsync(
                new MakeAssertionParams
                {
                    OriginalOptions = AssertionOptions.FromJson(stored.OptionsJson),
                    AssertionResponse = rawResponse,
                    StoredPublicKey = credential.PublicKey,
                    StoredSignatureCounter = credential.SignCount,
                    IsUserHandleOwnerOfCredentialIdCallback = (args, ct) =>
                        Task.FromResult(
                            args.UserHandle is not { Length: > 0 } || args.UserHandle.AsSpan().SequenceEqual(handle)
                        ),
                },
                cancellationToken
            );
        }
        catch (Fido2VerificationException)
        {
            return IdentityErrors.InvalidPasskeyAssertion;
        }
        catch (ArgumentException)
        {
            return IdentityErrors.InvalidPasskeyAssertion;
        }

        return new VerifiedPasskeyAssertion(credential, verified.SignCount, CloneSuspected: false);
    }

    /// <summary>
    /// The signature counter sits at authenticatorData bytes 33..37 (rpIdHash 32 + flags 1 + counter 4,
    /// big-endian). Returns 0 when the structure is too short — the Fido2 verifier then rejects it.
    /// </summary>
    private static uint ReadSignCount(byte[] authenticatorData) =>
        authenticatorData.Length >= 37 ? BinaryPrimitives.ReadUInt32BigEndian(authenticatorData.AsSpan(33, 4)) : 0;

    private const string DefaultLabel = "Passkey";

    /// <summary>The WebAuthn user handle: 32 ASCII chars of the user id ("N" format) — stable, opaque, non-identifying.</summary>
    private static byte[] UserHandle(Guid userId) => Encoding.ASCII.GetBytes(userId.ToString("N"));

    private static Fido2User ToFido2User(User user) =>
        new()
        {
            Name = user.Email!,
            DisplayName = user.DisplayName,
            Id = UserHandle(user.Id),
        };

    private async Task SaveChallengeAsync(
        string purpose,
        byte[] challenge,
        StoredPasskeyChallenge payload,
        TimeSpan timeToLive,
        CancellationToken cancellationToken
    )
    {
        await challenges.SaveAsync(purpose, PasskeyBase64Url.Encode(challenge), payload, timeToLive, cancellationToken);
        LogChallengeIssued(purpose);
    }

    /// <summary>Resolves the challenge key from the clientDataJSON the browser echoed back, then consumes it once.</summary>
    private async Task<StoredPasskeyChallenge?> ConsumeChallengeAsync(
        string purpose,
        byte[] clientDataJson,
        CancellationToken cancellationToken
    )
    {
        string? challengeKey;
        try
        {
            using var document = JsonDocument.Parse(clientDataJson);
            challengeKey =
                document.RootElement.TryGetProperty("challenge", out var challenge)
                && challenge.ValueKind == JsonValueKind.String
                    ? challenge.GetString()
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }

        return challengeKey is null ? null : await challenges.ConsumeAsync(purpose, challengeKey, cancellationToken);
    }

    private static AuthenticatorTransport[] ParseTransports(IReadOnlyList<string>? transports) =>
        transports?.Select(ParseTransport).Where(t => t is not null).Select(t => t!.Value).ToArray() ?? [];

    private static AuthenticatorTransport? ParseTransport(string value) =>
        value.Trim().ToLowerInvariant() switch
        {
            "usb" => AuthenticatorTransport.Usb,
            "nfc" => AuthenticatorTransport.Nfc,
            "ble" => AuthenticatorTransport.Ble,
            "internal" => AuthenticatorTransport.Internal,
            "hybrid" => AuthenticatorTransport.Hybrid,
            "smart-card" or "smartcard" => AuthenticatorTransport.SmartCard,
            _ => null,
        };

    private static string ToTransportString(AuthenticatorTransport transport) =>
        transport switch
        {
            AuthenticatorTransport.Usb => "usb",
            AuthenticatorTransport.Nfc => "nfc",
            AuthenticatorTransport.Ble => "ble",
            AuthenticatorTransport.Internal => "internal",
            AuthenticatorTransport.Hybrid => "hybrid",
            AuthenticatorTransport.SmartCard => "smart-card",
            _ => transport.ToString().ToLowerInvariant(),
        };

    private static string ToTypeString(PublicKeyCredentialType type) =>
        type == PublicKeyCredentialType.PublicKey ? "public-key" : "invalid";

    private PasskeyCreationOptionsDto ToCreationDto(CredentialCreateOptions o) =>
        new(
            new PasskeyRpDto(o.Rp.Id, o.Rp.Name),
            new PasskeyUserDto(PasskeyBase64Url.Encode(o.User.Id), o.User.Name, o.User.DisplayName),
            PasskeyBase64Url.Encode(o.Challenge),
            [.. o.PubKeyCredParams.Select(p => new PasskeyCredParamDto(ToTypeString(p.Type), (long)p.Alg))],
            o.Timeout,
            o.Attestation.ToString().ToLowerInvariant(),
            new PasskeyAuthenticatorSelectionDto(
                o.AuthenticatorSelection.AuthenticatorAttachment?.ToString().ToLowerInvariant(),
                o.AuthenticatorSelection.ResidentKey.ToString().ToLowerInvariant(),
                // Legacy boolean view of ResidentKey (Level 2 JSON keeps both); RequireResidentKey on the
                // library type is obsolete, so derive: anything but "discouraged" requires a resident key.
                o.AuthenticatorSelection.ResidentKey != ResidentKeyRequirement.Discouraged,
                o.AuthenticatorSelection.UserVerification.ToString().ToLowerInvariant()
            ),
            [.. o.ExcludeCredentials.Select(ToDescriptorDto)]
        );

    private PasskeyAssertionOptionsDto ToAssertionDto(AssertionOptions o) =>
        new(
            PasskeyBase64Url.Encode(o.Challenge),
            o.Timeout,
            o.RpId ?? options.Value.Rpid,
            [.. o.AllowCredentials.Select(ToDescriptorDto)],
            o.UserVerification?.ToString().ToLowerInvariant() ?? "preferred"
        );

    private static PasskeyCredentialDescriptorDto ToDescriptorDto(PublicKeyCredentialDescriptor d) =>
        new(
            ToTypeString(d.Type),
            PasskeyBase64Url.Encode(d.Id),
            d.Transports is { Length: > 0 } ? [.. d.Transports.Select(ToTransportString)] : null
        );

    [LoggerMessage(EventId = 2102, Level = LogLevel.Debug, Message = "Passkey challenge issued (Purpose = {Purpose})")]
    private partial void LogChallengeIssued(string purpose);
}
