using CoinBucket.BuildingBlocks.Application.Idempotency;
using CoinBucket.BuildingBlocks.Infrastructure.Http;
using CoinBucket.BuildingBlocks.Infrastructure.Idempotency;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.BuildingBlocks.Infrastructure;

public static class IdempotencyExtensions
{
    /// <summary>
    /// Registers the LED-003 idempotency infrastructure: the PostgreSQL key store and the
    /// <see cref="IdempotencyKeyFilter"/> endpoint filter. Call once (the Ledger module already does).
    /// Endpoints opt in per route with <c>.AddEndpointFilter&lt;IdempotencyKeyFilter&gt;()</c>.
    /// </summary>
    public static IServiceCollection AddIdempotency(this IServiceCollection services)
    {
        services.AddScoped<IIdempotencyStore, IdempotencyKeyService>();
        services.AddScoped<IdempotencyKeyFilter>();
        return services;
    }
}
