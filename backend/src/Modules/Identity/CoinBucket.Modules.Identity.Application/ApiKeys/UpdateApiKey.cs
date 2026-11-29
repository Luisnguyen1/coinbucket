using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Application.Security;
using CoinBucket.Modules.Identity.Domain.ApiKeys;
using ApiKey = CoinBucket.Modules.Identity.Domain.ApiKeys.ApiKey;
using CoinBucket.Modules.Identity.Domain.Users;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Hybrid;

namespace CoinBucket.Modules.Identity.Application.ApiKeys;

public sealed record UpdateApiKeyCommand(
    Guid UserId,
    Guid Id,
    string? Label,
    IReadOnlyList<string>? Scopes,
    IReadOnlyList<string>? IpWhitelist,
    string TwoFactorCode
) : ICommand<ApiKeyDto>;

internal sealed class UpdateApiKeyValidator : AbstractValidator<UpdateApiKeyCommand>
{
    public UpdateApiKeyValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.TwoFactorCode).NotEmpty();
        RuleFor(x => x.Label).MaximumLength(ApiKey.LabelMaxLength).When(x => x.Label is not null);
        RuleFor(x => x.Scopes)
            .Must(s => s is null || ApiKeyScopeNames.TryParse(s, out _))
            .WithMessage("Scopes must be a subset of: read, trade, withdraw.");
        RuleFor(x => x.IpWhitelist)
            .Must(w => w is null || w.Count <= ApiKey.MaxIpWhitelistEntries)
            .WithMessage($"At most {ApiKey.MaxIpWhitelistEntries} IP whitelist entries are allowed.");
        RuleFor(x => x.IpWhitelist)
            .Must(w => w is null || ApiKeyIpWhitelist.TryNormalize(w, out _))
            .WithMessage("IP whitelist entries must be valid IP addresses or CIDR ranges.");
    }
}

internal sealed class UpdateApiKeyHandler(
    UserManager<User> userManager,
    IApiKeyRepository apiKeys,
    ITotpReplayGuard replayGuard,
    SecurityEventPublisher securityEvents,
    IApiKeySecurityNotifier notifier,
    HybridCache cache,
    TimeProvider timeProvider
) : ICommandHandler<UpdateApiKeyCommand, ApiKeyDto>
{
    public async Task<Result<ApiKeyDto>> Handle(UpdateApiKeyCommand command, CancellationToken cancellationToken)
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

        var key = await apiKeys.GetAsync(command.Id, command.UserId, cancellationToken);
        if (key is null || key.IsRevoked)
        {
            return ApiKeyErrors.NotFound;
        }

        var code = command.TwoFactorCode.Trim().Replace(" ", string.Empty);
        if (!await replayGuard.TryConsumeAsync(user.Id, code, cancellationToken))
        {
            return IdentityErrors.InvalidTwoFactorCode;
        }

        var valid = await userManager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, code);
        if (!valid)
        {
            return IdentityErrors.InvalidTwoFactorCode;
        }

        ApiKeyScopes? scopes = null;
        if (command.Scopes is not null)
        {
            if (!ApiKeyScopeNames.TryParse(command.Scopes, out var parsed))
            {
                return Result.Failure<ApiKeyDto>(
                    new Error("General.Validation", "Scopes must be a subset of: read, trade, withdraw.", ErrorType.Failure)
                );
            }

            scopes = parsed;
        }

        string[]? ipWhitelist = null;
        if (command.IpWhitelist is not null)
        {
            if (!ApiKeyIpWhitelist.TryNormalize(command.IpWhitelist, out var normalized))
            {
                return ApiKeyErrors.InvalidIpWhitelist;
            }

            ipWhitelist = normalized;
        }

        var effectiveScopes = scopes ?? key.Scopes;
        var effectiveWhitelist = ipWhitelist ?? key.IpWhitelist;
        if (effectiveScopes.HasFlag(ApiKeyScopes.Withdraw) && effectiveWhitelist.Length == 0)
        {
            return ApiKeyErrors.WithdrawScopeRequiresIpWhitelist;
        }

        key.Update(command.Label, scopes, ipWhitelist, timeProvider.GetUtcNow());
        await apiKeys.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync($"api-key:{key.KeyId}", cancellationToken);

        await securityEvents.PublishAsync(
            user.Id,
            CoinBucket.Modules.Identity.Contracts.SecurityActions.ApiKeyUpdated,
            user.Email,
            new Dictionary<string, string> { ["apiKeyId"] = key.Id.ToString(), ["keyId"] = key.KeyId },
            cancellationToken
        );
        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            await notifier.NotifyUpdatedAsync(user.Id, user.Email, key.Label, cancellationToken);
        }

        return ApiKeyDto.From(key);
    }
}
