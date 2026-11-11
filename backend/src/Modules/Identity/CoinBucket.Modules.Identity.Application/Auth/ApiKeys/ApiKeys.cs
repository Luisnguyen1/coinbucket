using System.Net;
using System.Security.Cryptography;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.Modules.Identity.Application.Auth.ApiKeys;

/// <summary>Generates the public key id and the one-time HMAC secret. The secret is 70+ chars, URL-safe.</summary>
internal static class ApiKeyCredentials
{
    public static (string KeyId, string Secret) Generate()
    {
        var keyId = "cbk_" + Base64Url(RandomNumberGenerator.GetBytes(15));
        var secret = "cbk_secret_" + Base64Url(RandomNumberGenerator.GetBytes(51));
        return (keyId, secret);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>An API key as listed after creation (the secret only ever appears in the create response).</summary>
public sealed record ApiKeyDto(
    Guid Id,
    string KeyId,
    string Label,
    IReadOnlyList<string> Scopes,
    IReadOnlyList<string> IpWhitelist,
    bool Requires2Fa,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastUsedAt,
    DateTimeOffset? RevokedAt
)
{
    public static ApiKeyDto From(ApiKey key) =>
        new(
            key.Id,
            key.KeyId,
            key.Label,
            key.Scopes,
            key.IpWhitelist,
            key.Requires2Fa,
            key.CreatedAt,
            key.LastUsedAt,
            key.RevokedAt
        );
}

/// <summary>Create response: includes the plaintext secret exactly once. Store it now — it is never shown again.</summary>
public sealed record ApiKeyCreatedDto(
    Guid Id,
    string KeyId,
    string Secret,
    string Label,
    IReadOnlyList<string> Scopes,
    IReadOnlyList<string> IpWhitelist,
    bool Requires2Fa,
    DateTimeOffset CreatedAt
);

public sealed record CreateApiKeyCommand(
    Guid UserId,
    string Label,
    IReadOnlyList<string> Scopes,
    IReadOnlyList<string> IpWhitelist,
    bool Requires2Fa = false
) : ICommand<ApiKeyCreatedDto>;

internal sealed class CreateApiKeyValidator : AbstractValidator<CreateApiKeyCommand>
{
    public CreateApiKeyValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Label).NotEmpty().MaximumLength(ApiKey.LabelMaxLength);

        RuleFor(c => c.Scopes)
            .NotEmpty()
            .Must(s => s.Count == s.Distinct(StringComparer.OrdinalIgnoreCase).Count())
            .WithMessage("Scopes must not contain duplicates.")
            .Must(s => s.All(x => ApiKey.ValidScopes.Contains(x.ToLowerInvariant())))
            .WithMessage("Scopes must be a subset of: read, trade, withdraw.");

        RuleFor(c => c.IpWhitelist)
            .Must(list => list.Count <= ApiKey.MaxIpWhitelistEntries)
            .WithMessage($"At most {ApiKey.MaxIpWhitelistEntries} IP whitelist entries are allowed.")
            .Must(list => list.All(ip => ip.Length <= 45 && IPAddress.TryParse(ip, out _)))
            .WithMessage("Every IP whitelist entry must be a valid IPv4 or IPv6 address.");

        // Withdraw moves money: it is only allowed on keys locked to an IP whitelist.
        RuleFor(c => c)
            .Must(c => !c.Scopes.Contains("withdraw", StringComparer.OrdinalIgnoreCase) || c.IpWhitelist.Count > 0)
            .WithMessage("Withdraw scope requires a non-empty IP whitelist.")
            .WithName("IpWhitelist");
    }
}

internal sealed class CreateApiKeyHandler(
    UserManager<User> userManager,
    IApiKeyRepository apiKeys,
    [FromKeyedServices(SecretPurposes.ApiKey)] ISecretProtector protector,
    TimeProvider timeProvider
) : ICommandHandler<CreateApiKeyCommand, ApiKeyCreatedDto>
{
    public async Task<Result<ApiKeyCreatedDto>> Handle(CreateApiKeyCommand command, CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        if (command.Requires2Fa && !user.TwoFactorEnabled)
        {
            return IdentityErrors.ApiKeyTwoFactorRequired;
        }

        var (keyId, secret) = ApiKeyCredentials.Generate();
        var key = ApiKey.Create(
            user.Id,
            keyId,
            command.Label.Trim(),
            protector.Protect(secret),
            command.Scopes.Select(s => s.ToLowerInvariant()).ToList(),
            [.. command.IpWhitelist.Select(ip => ip.Trim())],
            command.Requires2Fa,
            timeProvider.GetUtcNow()
        );

        apiKeys.Add(key);
        await apiKeys.SaveChangesAsync(cancellationToken);

        return new ApiKeyCreatedDto(
            key.Id,
            key.KeyId,
            secret,
            key.Label,
            key.Scopes,
            key.IpWhitelist,
            key.Requires2Fa,
            key.CreatedAt
        );
    }
}

public sealed record GetApiKeysQuery(Guid UserId) : IQuery<IReadOnlyList<ApiKeyDto>>;

internal sealed class GetApiKeysHandler(IApiKeyRepository apiKeys)
    : IQueryHandler<GetApiKeysQuery, IReadOnlyList<ApiKeyDto>>
{
    public async Task<Result<IReadOnlyList<ApiKeyDto>>> Handle(
        GetApiKeysQuery query,
        CancellationToken cancellationToken
    )
    {
        var keys = await apiKeys.ListForUserAsync(query.UserId, cancellationToken);
        return keys.Select(ApiKeyDto.From).ToList();
    }
}

public sealed record RevokeApiKeyCommand(Guid UserId, Guid ApiKeyId) : ICommand;

internal sealed class RevokeApiKeyHandler(IApiKeyRepository apiKeys, TimeProvider timeProvider)
    : ICommandHandler<RevokeApiKeyCommand>
{
    public async Task<Result> Handle(RevokeApiKeyCommand command, CancellationToken cancellationToken)
    {
        var key = await apiKeys.GetAsync(command.ApiKeyId, command.UserId, cancellationToken);
        if (key is null)
        {
            return IdentityErrors.ApiKeyNotFound;
        }

        key.Revoke(timeProvider.GetUtcNow());
        await apiKeys.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
