using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain;
using CoinBucket.Modules.Market.Domain.Coins;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Application.Analysis;

public sealed record GetCoinAnalysisQuery(string Slug, string Interval = "1h", int Limit = 120, string Currency = "USD")
    : IQuery<CoinAnalysisDto>;

internal sealed class GetCoinAnalysisValidator : AbstractValidator<GetCoinAnalysisQuery>
{
    public GetCoinAnalysisValidator()
    {
        RuleFor(q => q.Slug).NotEmpty().MaximumLength(128);
        RuleFor(q => q.Interval)
            .Must(i => CandleInterval.TryParse(i, out _))
            .WithMessage($"Interval must be one of: {string.Join(", ", CandleInterval.All.Select(i => i.Code))}.");
        RuleFor(q => q.Limit).InclusiveBetween(1, 1000);
        RuleFor(q => q.Currency).Length(3);
    }
}

internal sealed class GetCoinAnalysisHandler(
    IMarketDbContext db,
    ICandleReader candleReader,
    IFxService fx,
    TimeProvider timeProvider
) : IQueryHandler<GetCoinAnalysisQuery, CoinAnalysisDto>
{
    public async Task<Result<CoinAnalysisDto>> Handle(GetCoinAnalysisQuery query, CancellationToken cancellationToken)
    {
        var slug = query.Slug.Trim().ToLowerInvariant();
        var coin = await db.Coins.AsNoTracking().SingleOrDefaultAsync(c => c.Slug == slug, cancellationToken);
        if (coin is null)
        {
            return MarketErrors.CoinNotFound(slug);
        }

        var currency = query.Currency.Trim().ToUpperInvariant();
        var fxRate = await fx.GetRateAsync(currency, cancellationToken);
        if (fxRate.IsFailure)
        {
            return fxRate.Error;
        }

        CandleInterval.TryParse(query.Interval, out var interval);
        var candles = await candleReader.GetCandlesAsync(coin.Id, interval, query.Limit, cancellationToken);

        var analysis = QuantitativeIndicators.Analyze(
            coin,
            candles,
            interval.Code,
            currency,
            fxRate.Value,
            timeProvider.GetUtcNow()
        );

        return Result.Success(analysis);
    }
}
