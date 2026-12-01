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

public sealed record RevokeApiKeyCommand(Guid UserId, Guid Id) : ICommand;

internal sealed class RevokeApiKeyValidator : AbstractValidator<RevokeApiKeyCommand>
{
    public RevokeApiKeyValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Id).NotEmpty();
    }
}

internal sealed class RevokeApiKeyHandler(
    UserManager<User> userManager,
    IApiKeyRepository apiKeys,
    SecurityEventPublisher securityEvents,
    IApiKeySecurityNotifier notifier,
    HybridCache cache,
    TimeProvider timeProvider
) : ICommandHandler<RevokeApiKeyCommand>
{
    public async Task<Result> Handle(RevokeApiKeyCommand command, CancellationToken cancellationToken)
    {
        var key = await apiKeys.GetAsync(command.Id, command.UserId, cancellationToken);
        if (key is null)
        {
            return ApiKeyErrors.NotFound;
        }

        if (key.IsRevoked)
        {
            return Result.Success();
        }

        key.Revoke(timeProvider.GetUtcNow());
        await apiKeys.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync($"api-key:{key.KeyId}", cancellationToken);

        var user = await userManager.FindByIdAsync(command.UserId.ToString());
        await securityEvents.PublishAsync(
            command.UserId,
            CoinBucket.Modules.Identity.Contracts.SecurityActions.ApiKeyRevoked,
            user?.Email,
            new Dictionary<string, string> { ["apiKeyId"] = key.Id.ToString(), ["keyId"] = key.KeyId },
            cancellationToken
        );
        if (!string.IsNullOrWhiteSpace(user?.Email))
        {
            await notifier.NotifyRevokedAsync(user.Id, user.Email, key.Label, cancellationToken);
        }

        return Result.Success();
    }
}
