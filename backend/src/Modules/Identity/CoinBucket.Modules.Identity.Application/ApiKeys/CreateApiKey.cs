using System.Security.Cryptography;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Domain.ApiKeys;
using ApiKey = CoinBucket.Modules.Identity.Domain.ApiKeys.ApiKey;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;

namespace CoinBucket.Modules.Identity.Application.ApiKeys;

public sealed record ApiKeyCreatedDto(
    Guid Id,
    string ApiKey,
    string Secret,
    IReadOnlyList<string> Scopes,
    string[] IpWhitelist,
    DateTimeOffset? ExpiresAt
);

public sealed record CreateApiKeyCommand(
    Guid UserId,
    string Label,
    IReadOnlyList<string> Scopes,
    IReadOnlyList<string>? IpWhitelist,
    string TwoFactorCode
) : ICommand<ApiKeyCreatedDto>;

internal sealed class CreateApiKeyValidator : AbstractValidator<CreateApiKeyCommand>
{
    public CreateApiKeyValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Label).NotEmpty().MaximumLength(ApiKey.LabelMaxLength);
        RuleFor(x => x.TwoFactorCode).NotEmpty();
        RuleFor(x => x.Scopes)
            .NotEmpty()
            .Must(s => ApiKeyScopeNames.TryParse(s, out _))
            .WithMessage("Scopes must be a subset of: read, trade, withdraw.");
        RuleFor(x => x.IpWhitelist)
            .Must(w => w is null || w.Count <= ApiKey.MaxIpWhitelistEntries)
            .WithMessage($"At most {ApiKey.MaxIpWhitelistEntries} IP whitelist entries are allowed.");
        RuleFor(x => x.IpWhitelist)
            .Must(w => w is null || ApiKeyIpWhitelist.TryNormalize(w, out _))
            .WithMessage("IP whitelist entries must be valid IP addresses or CIDR ranges.");
    }
}

internal sealed class CreateApiKeyHandler(
    UserManager<User> userManager,
    IApiKeyRepository apiKeys,
    IApiKeySecretProtector protector,
    ITotpReplayGuard replayGuard,
    SecurityEventPublisher securityEvents,
    IApiKeySecurityNotifier notifier,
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

        if (!user.TwoFactorEnabled)
        {
            return ApiKeyErrors.TwoFactorRequired;
        }

        if (!ApiKeyScopeNames.TryParse(command.Scopes, out var scopes))
        {
            return Result.Failure<ApiKeyCreatedDto>(
                new Error("General.Validation", "Scopes must be a subset of: read, trade, withdraw.", ErrorType.Failure)
            );
        }

        if (!ApiKeyIpWhitelist.TryNormalize(command.IpWhitelist, out var ipWhitelist))
        {
            return ApiKeyErrors.InvalidIpWhitelist;
        }

        if (scopes.HasFlag(ApiKeyScopes.Withdraw) && ipWhitelist.Length == 0)
        {
            return ApiKeyErrors.WithdrawScopeRequiresIpWhitelist;
        }

        var code = command.TwoFactorCode.Trim().Replace(" ", string.Empty);
        if (!await replayGuard.TryConsumeAsync(user.Id, code, cancellationToken))
        {
            return IdentityErrors.InvalidTwoFactorCode;
        }

        var valid = await userManager.VerifyTwoFactorTokenAsync(
            user,
            TokenOptions.DefaultAuthenticatorProvider,
            code
        );
        if (!valid)
        {
            return IdentityErrors.InvalidTwoFactorCode;
        }

        var now = timeProvider.GetUtcNow();
        var activeCount = await apiKeys.CountActiveForUserAsync(user.Id, now, cancellationToken);
        if (activeCount >= ApiKey.MaxActiveKeysPerUser)
        {
            return ApiKeyErrors.LimitReached;
        }

        var keyId = GenerateKeyId();
        var secret = GenerateSecret();
        var entity = ApiKey.Create(user.Id, command.Label, keyId, protector.Protect(secret), scopes, ipWhitelist, now);

        apiKeys.Add(entity);
        await apiKeys.SaveChangesAsync(cancellationToken);

        await securityEvents.PublishAsync(
            user.Id,
            CoinBucket.Modules.Identity.Contracts.SecurityActions.ApiKeyCreated,
            user.Email,
            new Dictionary<string, string> { ["apiKeyId"] = entity.Id.ToString(), ["keyId"] = entity.KeyId },
            cancellationToken
        );
        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            await notifier.NotifyCreatedAsync(user.Id, user.Email, entity.Label, cancellationToken);
        }

        return new ApiKeyCreatedDto(entity.Id, entity.KeyId, secret, entity.Scopes.ToNames(), entity.IpWhitelist, entity.ExpiresAt);
    }

    private static string GenerateKeyId()
    {
        const string alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
        Span<byte> bytes = stackalloc byte[32];
        RandomNumberGenerator.Fill(bytes);
        var chars = new char[32];
        for (var i = 0; i < chars.Length; i++)
        {
            chars[i] = alphabet[bytes[i] % alphabet.Length];
        }

        return "cbk_" + new string(chars);
    }

    private static string GenerateSecret() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
