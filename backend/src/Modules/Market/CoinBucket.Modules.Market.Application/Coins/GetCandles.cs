using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain;
using CoinBucket.Modules.Market.Domain.Coins;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Application.Coins;

public sealed record GetCandlesQuery(string Slug, string Interval = "1h", int Limit = 200)
    : IQuery<IReadOnlyList<Candle>>;

internal sealed class GetCandlesValidator : AbstractValidator<GetCandlesQuery>
{
    public GetCandlesValidator()
    {
        RuleFor(q => q.Interval)
            .Must(i => CandleInterval.TryParse(i, out _))
            .WithMessage($"Interval must be one of: {string.Join(", ", CandleInterval.All.Select(i => i.Code))}.");
        RuleFor(q => q.Limit).InclusiveBetween(1, 1000);
    }
}

internal sealed class GetCandlesHandler(IMarketDbContext db, ICandleReader candles)
    : IQueryHandler<GetCandlesQuery, IReadOnlyList<Candle>>
{
    public async Task<Result<IReadOnlyList<Candle>>> Handle(GetCandlesQuery query, CancellationToken cancellationToken)
    {
        var slug = query.Slug.Trim().ToLowerInvariant();
        var coinId = await db
            .Coins.Where(c => c.Slug == slug)
            .Select(c => (Guid?)c.Id)
            .SingleOrDefaultAsync(cancellationToken);

        if (coinId is null)
        {
            return MarketErrors.CoinNotFound(slug);
        }

        CandleInterval.TryParse(query.Interval, out var interval);
        return Result.Success(await candles.GetCandlesAsync(coinId.Value, interval, query.Limit, cancellationToken));
    }
}
