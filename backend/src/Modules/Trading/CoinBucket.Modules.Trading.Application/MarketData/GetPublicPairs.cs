using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Trading.Application.MarketData;

/// <summary>A pair as published by GET /api/trading/pairs (MDX): filters as strings (ADR-0005).</summary>
public sealed record PublicPairDto(
    string Symbol,
    string BaseAsset,
    string QuoteAsset,
    string Status,
    string TickSize,
    string StepSize,
    string MinNotional
);

public sealed record GetPublicPairsQuery : IQuery<IReadOnlyList<PublicPairDto>>;

internal sealed class GetPublicPairsHandler(ITradingDbContext db)
    : IQueryHandler<GetPublicPairsQuery, IReadOnlyList<PublicPairDto>>
{
    public async Task<Result<IReadOnlyList<PublicPairDto>>> Handle(
        GetPublicPairsQuery query,
        CancellationToken cancellationToken
    )
    {
        var pairs = await db.Pairs.AsNoTracking().OrderBy(p => p.Symbol).ToListAsync(cancellationToken);
        return Result.Success(
            (IReadOnlyList<PublicPairDto>)
                [
                    .. pairs.Select(p => new PublicPairDto(
                        p.Symbol,
                        p.BaseAsset,
                        p.QuoteAsset,
                        p.Status == PairStatus.Trading ? "trading" : "halted",
                        AmountText.Format(p.TickSize),
                        AmountText.Format(p.StepSize),
                        AmountText.Format(p.MinNotional)
                    )),
                ]
        );
    }
}
