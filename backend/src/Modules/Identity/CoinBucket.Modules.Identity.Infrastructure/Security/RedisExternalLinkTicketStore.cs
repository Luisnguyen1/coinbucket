using System.Security.Cryptography;
using CoinBucket.Modules.Identity.Application.Abstractions;
using StackExchange.Redis;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

/// <summary>
/// Short-lived, single-use link tickets kept in Redis. The raw ticket is the key, so a consumed or
/// expired ticket can never be replayed.
/// </summary>
internal sealed class RedisExternalLinkTicketStore(IConnectionMultiplexer redis) : IExternalLinkTicketStore
{
    private const string Prefix = "coinbucket:external-link";

    public async Task<string> CreateAsync(
        Guid userId,
        string provider,
        TimeSpan lifetime,
        CancellationToken cancellationToken
    )
    {
        var ticket = Convert
            .ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        await redis.GetDatabase().StringSetAsync(Key(provider, ticket), userId.ToString(), lifetime);

        return ticket;
    }

    public async Task<Guid?> ConsumeAsync(string ticket, string provider, CancellationToken cancellationToken)
    {
        var database = redis.GetDatabase();
        var key = Key(provider, ticket);
        var value = await database.StringGetAsync(key);

        if (value.IsNullOrEmpty)
        {
            return null;
        }

        // Only one caller may win the delete, which makes the ticket single use even under a race.
        if (!await database.KeyDeleteAsync(key))
        {
            return null;
        }

        return Guid.TryParse(value.ToString(), out var userId) ? userId : null;
    }

    private static string Key(string provider, string ticket) => $"{Prefix}:{provider.ToLowerInvariant()}:{ticket}";
}
