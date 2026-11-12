using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Trading.Application.Convert;

/// <summary>POST /api/trading/convert/quote request (PRD-001): {fromAsset, toAsset, fromAmount}.</summary>
public sealed record CreateConvertQuoteCommand(Guid UserId, string FromAsset, string ToAsset, string FromAmount)
    : ICommand<ConvertQuoteDto>;

/// <summary>The pinned quote response (PRD-001). Amounts as strings per ADR-0005; route = pair symbols in order.</summary>
public sealed record ConvertQuoteDto(
    Guid QuoteId,
    string FromAsset,
    string ToAsset,
    string FromAmount,
    string ToAmount,
    string Price,
    DateTimeOffset ExpiresAt,
    IReadOnlyList<string> Route
);

internal sealed class CreateConvertQuoteValidator : AbstractValidator<CreateConvertQuoteCommand>
{
    public CreateConvertQuoteValidator()
    {
        RuleFor(c => c.FromAsset)
            .NotEmpty()
            .MaximumLength(TradingPair.AssetCodeMaxLength)
            .Matches("^[A-Za-z0-9]+$")
            .WithMessage("FromAsset must be an asset code like 'BTC'.");
        RuleFor(c => c.ToAsset)
            .NotEmpty()
            .MaximumLength(TradingPair.AssetCodeMaxLength)
            .Matches("^[A-Za-z0-9]+$")
            .WithMessage("ToAsset must be an asset code like 'USDT'.");
        RuleFor(c => c.FromAsset)
            .Must(
                (command, _) => !string.Equals(command.FromAsset, command.ToAsset, StringComparison.OrdinalIgnoreCase)
            )
            .WithMessage("FromAsset and toAsset must differ.");
        RuleFor(c => c.FromAmount)
            .Must(a => AmountText.TryParse(a, out var v) && v > 0m)
            .WithMessage("FromAmount must be a positive decimal string (e.g. '0.5').");
    }
}

/// <summary>
/// Prices a conversion by walking the live books (PRD-001): direct pair when one exists, else
/// from→USDT→to. Every leg must be a trading pair; each leg's output feeds the next leg's input. The quote
/// is stored in-memory, single-use, and valid for the configured window (default 15s).
/// </summary>
internal sealed class CreateConvertQuoteHandler(
    ITradingDbContext db,
    IExchangeMarketData marketData,
    IConvertQuoteStore store,
    IOptions<ConvertQuoteOptions> options,
    TimeProvider timeProvider
) : ICommandHandler<CreateConvertQuoteCommand, ConvertQuoteDto>
{
    public async Task<Result<ConvertQuoteDto>> Handle(
        CreateConvertQuoteCommand command,
        CancellationToken cancellationToken
    )
    {
        var fromAsset = command.FromAsset.Trim().ToUpperInvariant();
        var toAsset = command.ToAsset.Trim().ToUpperInvariant();
        var fromAmount = AmountText.Parse(command.FromAmount, "fromAmount");

        var pairs = await db
            .Pairs.AsNoTracking()
            .Where(p => p.Status == PairStatus.Trading)
            .Select(p => new
            {
                p.Symbol,
                p.BaseAsset,
                p.QuoteAsset,
            })
            .ToListAsync(cancellationToken);
        var pairIndex = pairs.ToDictionary(
            p => p.Symbol,
            p => new ConvertBook.RoutePair(p.Symbol, p.BaseAsset, p.QuoteAsset)
        );

        var legs = ConvertBook.ResolveRoute(fromAsset, toAsset, [.. pairIndex.Values]);
        if (legs is null)
        {
            return TradingErrors.ConvertRouteNotFound(fromAsset, toAsset);
        }

        // Load the full pair rows (filters) for the resolved route only.
        var legPairs = new List<TradingPair>(legs.Count);
        foreach (var leg in legs)
        {
            var pair = await db.Pairs.AsNoTracking().SingleOrDefaultAsync(p => p.Symbol == leg.Pair, cancellationToken);
            if (pair is null || pair.Status != PairStatus.Trading)
            {
                return TradingErrors.ConvertRouteNotFound(fromAsset, toAsset);
            }

            legPairs.Add(pair);
        }

        var output = fromAmount;
        for (var i = 0; i < legs.Count; i++)
        {
            var result = ConvertPricing.WalkLeg(marketData, legPairs[i], legs[i], output, applyBuyBufferScaling: true);
            if (result.IsFailure)
            {
                return result.Error;
            }

            output = result.Value;
        }

        if (output <= 0m)
        {
            return TradingErrors.ConvertBelowMinimum();
        }

        var settings = options.Value;
        var quote = store.Add(
            new ConvertQuote(
                Guid.CreateVersion7(),
                command.UserId,
                fromAsset,
                toAsset,
                fromAmount,
                output,
                legs,
                timeProvider.GetUtcNow().AddSeconds(settings.QuoteValiditySeconds)
            )
        );
        _ = store.SweepExpired(TimeSpan.FromSeconds(settings.ResultGraceSeconds), timeProvider.GetUtcNow());

        return new ConvertQuoteDto(
            quote.QuoteId,
            quote.FromAsset,
            quote.ToAsset,
            AmountText.Format(quote.FromAmount),
            AmountText.Format(quote.ToAmount),
            AmountText.Format(quote.ToAmount / quote.FromAmount),
            quote.ExpiresAt,
            [.. legs.Select(l => l.Pair)]
        );
    }
}
