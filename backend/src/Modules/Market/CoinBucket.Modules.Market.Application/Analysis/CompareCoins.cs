using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain;
using CoinBucket.Modules.Market.Domain.Coins;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Application.Analysis;

public sealed record CompareCoinsQuery(
    IReadOnlyList<string> Slugs,
    string Interval = "1d",
    int Limit = 60,
    string Currency = "USD"
) : IQuery<CoinComparisonDto>;

internal sealed class CompareCoinsValidator : AbstractValidator<CompareCoinsQuery>
{
    public CompareCoinsValidator()
    {
        RuleFor(q => q.Slugs)
            .NotEmpty()
            .WithMessage("At least 2 coin slugs are required for comparison.")
            .Must(slugs => slugs.Select(s => s.Trim().ToLowerInvariant()).Distinct().Count() is >= 2 and <= 4)
            .WithMessage("Provide between 2 and 4 distinct coin slugs.");
        RuleForEach(q => q.Slugs)
            .NotEmpty()
            .MaximumLength(128)
            .Matches("^[a-z0-9-]+$")
            .WithMessage("Slugs may only contain lowercase letters, digits and dashes.");
        RuleFor(q => q.Interval)
            .Must(i => CandleInterval.TryParse(i, out _))
            .WithMessage($"Interval must be one of: {string.Join(", ", CandleInterval.All.Select(i => i.Code))}.");
        RuleFor(q => q.Limit).InclusiveBetween(2, 1000);
        RuleFor(q => q.Currency).Length(3);
    }
}

internal sealed class CompareCoinsHandler(
    IMarketDbContext db,
    ICandleReader candleReader,
    IFxService fx,
    TimeProvider timeProvider
) : IQueryHandler<CompareCoinsQuery, CoinComparisonDto>
{
    public async Task<Result<CoinComparisonDto>> Handle(CompareCoinsQuery query, CancellationToken cancellationToken)
    {
        var normalizedSlugs = query
            .Slugs.Select(s => s.Trim().ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();

        var coins = await db
            .Coins.AsNoTracking()
            .Where(c => normalizedSlugs.Contains(c.Slug))
            .ToListAsync(cancellationToken);

        var coinsBySlug = coins.ToDictionary(c => c.Slug, StringComparer.Ordinal);
        foreach (var slug in normalizedSlugs)
        {
            if (!coinsBySlug.ContainsKey(slug))
            {
                return MarketErrors.CoinNotFound(slug);
            }
        }

        var currency = query.Currency.Trim().ToUpperInvariant();
        var fxRate = await fx.GetRateAsync(currency, cancellationToken);
        if (fxRate.IsFailure)
        {
            return fxRate.Error;
        }

        CandleInterval.TryParse(query.Interval, out var interval);
        var now = timeProvider.GetUtcNow();

        var analyzedCoins = new List<CoinAnalysisDto>(normalizedSlugs.Count);
        var series = new List<ComparisonSeriesDto>(normalizedSlugs.Count);
        var candleBundles = new List<(string Slug, IReadOnlyList<Candle> Candles)>(normalizedSlugs.Count);

        // Sequential reads because ICandleReader shares the scoped MarketDbContext.
        foreach (var slug in normalizedSlugs)
        {
            var coin = coinsBySlug[slug];
            var candles = await candleReader.GetCandlesAsync(coin.Id, interval, query.Limit, cancellationToken);
            candleBundles.Add((slug, candles));
            analyzedCoins.Add(
                QuantitativeIndicators.Analyze(coin, candles, interval.Code, currency, fxRate.Value, now)
            );
            series.Add(QuantitativeIndicators.BuildComparisonSeries(coin, candles, fxRate.Value));
        }

        var correlationMatrix = QuantitativeIndicators.ComputeCorrelationMatrix(candleBundles);

        return Result.Success(
            new CoinComparisonDto(interval.Code, currency, analyzedCoins, series, correlationMatrix, now)
        );
    }
}
