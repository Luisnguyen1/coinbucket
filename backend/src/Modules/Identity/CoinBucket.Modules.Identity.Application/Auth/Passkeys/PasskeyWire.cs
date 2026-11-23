namespace CoinBucket.Modules.Identity.Application.Auth.Passkeys;

/// <summary>
/// base64url (RFC 4648 §5, no padding) helpers for the WebAuthn wire contract. The browser API exchanges
/// binary fields as base64url strings; all passkey DTOs below use this encoding so the frontend never
/// touches raw CBOR or ArrayBuffer conversions beyond <c>base64url</c> helpers.
/// </summary>
public static class PasskeyBase64Url
{
    public static string Encode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>Decodes a base64url string. Throws <see cref="FormatException"/> on invalid input.</summary>
    public static byte[] Decode(string value)
    {
        if (value.Length % 4 == 1 || value.Any(c => !IsBase64UrlChar(c)))
        {
            throw new FormatException("Invalid base64url input.");
        }

        static bool IsBase64UrlChar(char c) =>
            c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_';

        var base64 = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '='));
    }

    public static bool TryDecode(string value, out byte[] bytes)
    {
        try
        {
            bytes = Decode(value);
            return true;
        }
        catch (FormatException)
        {
            bytes = [];
            return false;
        }
    }
}

// ---------------------------------------------------------------------------
// Credential creation options (response of POST /api/auth/passkeys/register/options).
// Mirrors the WebAuthn PublicKeyCredentialCreationOptions JSON so the frontend can pass it to
// navigator.credentials.create({ publicKey: body }) nearly verbatim.
// ---------------------------------------------------------------------------

/// <summary>Relying party identity: id must equal the site's effective domain.</summary>
public sealed record PasskeyRpDto(string Id, string Name);

/// <summary>User handle: Id is base64url bytes, stable per account, never identifying (no email).</summary>
public sealed record PasskeyUserDto(string Id, string Name, string DisplayName);

/// <summary>One public key algorithm accepted: Type is always "public-key"; Alg is a COSE identifier (-7 ES256, -257 RS256).</summary>
public sealed record PasskeyCredParamDto(string Type, long Alg);

/// <summary>Authenticator selection hints for credential creation.</summary>
public sealed record PasskeyAuthenticatorSelectionDto(
    string? AuthenticatorAttachment,
    string ResidentKey,
    bool RequireResidentKey,
    string UserVerification
);

/// <summary>An existing credential the authenticator should not re-register; Id is base64url.</summary>
public sealed record PasskeyCredentialDescriptorDto(string Type, string Id, IReadOnlyList<string>? Transports);

/// <summary>Credential-creation options; Challenge is base64url. Timeout is in milliseconds.</summary>
public sealed record PasskeyCreationOptionsDto(
    PasskeyRpDto Rp,
    PasskeyUserDto User,
    string Challenge,
    IReadOnlyList<PasskeyCredParamDto> PubKeyCredParams,
    ulong Timeout,
    string Attestation,
    PasskeyAuthenticatorSelectionDto AuthenticatorSelection,
    IReadOnlyList<PasskeyCredentialDescriptorDto> ExcludeCredentials
);

/// <summary>Assertion options (second factor and passwordless); Challenge is base64url. Timeout is in milliseconds.</summary>
public sealed record PasskeyAssertionOptionsDto(
    string Challenge,
    ulong Timeout,
    string RpId,
    IReadOnlyList<PasskeyCredentialDescriptorDto> AllowCredentials,
    string UserVerification
);

// ---------------------------------------------------------------------------
// Browser responses. Field names and nesting match what navigator.credentials.create()/get()
// returns after the frontend base64url-encodes the binary members; nothing else is required.
// ---------------------------------------------------------------------------

/// <summary>Result of navigator.credentials.create() for passkey registration, binary fields base64url-encoded.</summary>
public sealed record PasskeyAttestationResponseDto(
    string Id,
    string RawId,
    string? Type,
    PasskeyAttestationResponseDataDto Response
);

public sealed record PasskeyAttestationResponseDataDto(
    string AttestationObject,
    string ClientDataJSON,
    IReadOnlyList<string>? Transports
);

/// <summary>Result of navigator.credentials.get() for passkey authentication, binary fields base64url-encoded.</summary>
public sealed record PasskeyAssertionResponseDto(
    string Id,
    string RawId,
    string? Type,
    PasskeyAssertionResponseDataDto Response
);

public sealed record PasskeyAssertionResponseDataDto(
    string AuthenticatorData,
    string ClientDataJSON,
    string Signature,
    string? UserHandle
);
