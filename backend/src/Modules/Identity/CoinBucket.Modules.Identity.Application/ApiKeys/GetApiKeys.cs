using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.ApiKeys;
using ApiKey = CoinBucket.Modules.Identity.Domain.ApiKeys.ApiKey;
using FluentValidation;

namespace CoinBucket.Modules.Identity.Application.ApiKeys;

public sealed record ApiKeyDto(
    Guid Id,
    string Label,
    string ApiKey,
    IReadOnlyList<string> Scopes,
    string[] IpWhitelist,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset? LastUsedAt
)
{
    public static ApiKeyDto From(ApiKey key) =>
        new(
            key.Id,
            key.Label,
            key.KeyId,
            key.Scopes.ToNames(),
            key.IpWhitelist,
            key.CreatedAt,
            key.ExpiresAt,
            key.LastUsedAt
        );
}

public sealed record GetApiKeysQuery(Guid UserId) : IQuery<IReadOnlyList<ApiKeyDto>>;

internal sealed class GetApiKeysValidator : AbstractValidator<GetApiKeysQuery>
{
    public GetApiKeysValidator() => RuleFor(x => x.UserId).NotEmpty();
}

internal sealed class GetApiKeysHandler(IApiKeyRepository apiKeys) : IQueryHandler<GetApiKeysQuery, IReadOnlyList<ApiKeyDto>>
{
    public async Task<Result<IReadOnlyList<ApiKeyDto>>> Handle(GetApiKeysQuery query, CancellationToken cancellationToken)
    {
        var keys = await apiKeys.ListForUserAsync(query.UserId, cancellationToken);
        return keys.Select(ApiKeyDto.From).ToList();
    }
}
