using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Market.Application.Coins;

/// <summary>Compact 7-day price series for one coin: parallel arrays keep the payload small (display data).</summary>
public sealed record SparklineCoinDto(string Slug, string Symbol, long[] Times, decimal[] PricesUsd);

public sealed record SparklinesDto(IReadOnlyList<SparklineCoinDto> Coins, int Days, string Currency = "USD")
{
    public SparklinesDto ConvertTo(decimal ratePerUsd, string currency) =>
        this with
        {
            Coins = [.. Coins.Select(c => c with { PricesUsd = [.. c.PricesUsd.Select(p => p * ratePerUsd)] })],
            Currency = currency,
        };
}

public sealed record GetSparklinesQuery(IReadOnlyList<string> Slugs, int Days = 7, string Currency = "USD")
    : IQuery<SparklinesDto>;

internal sealed class GetSparklinesValidator : AbstractValidator<GetSparklinesQuery>
{
    private static readonly int[] AllowedDays = [1, 7, 30];

    public GetSparklinesValidator()
    {
        RuleFor(q => q.Slugs)
            .NotEmpty()
            .WithMessage("At least one slug is required.")
            .Must(s => s.Count <= 10)
            .WithMessage("At most 10 slugs per request.");
        RuleForEach(q => q.Slugs)
            .NotEmpty()
            .MaximumLength(128)
            .Matches("^[a-z0-9-]+$")
            .WithMessage("Slugs may only contain lowercase letters, digits and dashes.");
        RuleFor(q => q.Days)
            .Must(d => AllowedDays.Contains(d))
            .WithMessage($"Days must be one of: {string.Join(", ", AllowedDays)}.");
        RuleFor(q => q.Currency).Length(3);
    }
}

/// <summary>
/// Serves the market-table sparklines in one batched query (no N+1): each coin gets <c>SparklinePoints</c>
/// last-observed prices over the requested window, straight from the price ticks.
/// </summary>
internal sealed class GetSparklinesHandler(
    IMarketDbContext db,
    ISparklineReader sparklines,
    HybridCache cache,
    IFxService fx,
    IOptions<MarketReadsOptions> options
) : IQueryHandler<GetSparklinesQuery, SparklinesDto>
{
    private static readonly string[] CacheTags = [MarketCacheTags.Market];

    public async Task<Result<SparklinesDto>> Handle(GetSparklinesQuery query, CancellationToken cancellationToken)
    {
        var slugs = query.Slugs.Select(s => s.Trim().ToLowerInvariant()).Distinct().OrderBy(s => s).ToList();
        var days = query.Days;
        var key = $"market:sparklines:{string.Join(',', slugs)}:{days}";

        var sparkline = await cache.GetOrCreateAsync(
            key,
            async ct => await LoadAsync(slugs, days, ct),
            tags: CacheTags,
            cancellationToken: cancellationToken
        );
        if (sparkline is null)
        {
            return Result.Success(new SparklinesDto([], days));
        }

        var rate = await fx.GetRateAsync(query.Currency, cancellationToken);
        if (rate.IsFailure)
        {
            return rate.Error;
        }

        return rate.Value == 1 ? sparkline : sparkline.ConvertTo(rate.Value, query.Currency.ToUpperInvariant());
    }

    private async ValueTask<SparklinesDto> LoadAsync(
        IReadOnlyList<string> slugs,
        int days,
        CancellationToken cancellationToken
    )
    {
        var coins = await db
            .Coins.AsNoTracking()
            .Where(c => slugs.Contains(c.Slug))
            .Select(c => new
            {
                c.Id,
                c.Slug,
                c.Symbol,
            })
            .ToListAsync(cancellationToken);

        if (coins.Count == 0)
        {
            return new SparklinesDto([], days);
        }

        var points = await sparklines.GetSparklinesAsync(
            [.. coins.Select(c => c.Id)],
            days,
            options.Value.SparklinePoints,
            cancellationToken
        );

        var byCoin = points
            .GroupBy(p => p.CoinId)
            .ToDictionary(
                g => g.Key,
                g => (Times: g.Select(p => p.Time).ToArray(), Prices: g.Select(p => p.PriceUsd).ToArray())
            );

        var series = coins
            .Select(c =>
                byCoin.TryGetValue(c.Id, out var series)
                    ? new SparklineCoinDto(c.Slug, c.Symbol, series.Times, series.Prices)
                    : new SparklineCoinDto(c.Slug, c.Symbol, [], [])
            )
            .ToList();

        return new SparklinesDto(series, days);
    }
}
