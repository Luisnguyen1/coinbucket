using System.Collections.Concurrent;

namespace CoinBucket.Modules.Trading.Application.Convert;

/// <summary>The pinned execute response (PRD-001). Amounts as strings per ADR-0005.</summary>
public sealed record ConvertResultDto(
    Guid QuoteId,
    string FromAsset,
    string ToAsset,
    string FromAmount,
    string ToAmount,
    string AvgPrice
);

/// <summary>
/// A live convert quote (PRD-001): the walked-book amounts, the resolved route and the expiry. Quotes are
/// single-use: execution atomically claims the quote before any order is submitted, so a double click (or a
/// replayed request without an Idempotency-Key) cannot convert twice. The completed result is kept for the
/// sweep window so retries of a finished execution replay the same numbers.
/// </summary>
public sealed class ConvertQuote
{
    private int _consumed;

    public ConvertQuote(
        Guid quoteId,
        Guid userId,
        string fromAsset,
        string toAsset,
        decimal fromAmount,
        decimal toAmount,
        IReadOnlyList<ConvertBook.ConvertLeg> legs,
        DateTimeOffset expiresAt
    )
    {
        QuoteId = quoteId;
        UserId = userId;
        FromAsset = fromAsset;
        ToAsset = toAsset;
        FromAmount = fromAmount;
        ToAmount = toAmount;
        Legs = legs;
        ExpiresAt = expiresAt;
    }

    public Guid QuoteId { get; }

    public Guid UserId { get; }

    public string FromAsset { get; }

    public string ToAsset { get; }

    public decimal FromAmount { get; }

    public decimal ToAmount { get; }

    public IReadOnlyList<ConvertBook.ConvertLeg> Legs { get; }

    public DateTimeOffset ExpiresAt { get; }

    public bool IsConsumed => Volatile.Read(ref _consumed) == 1;

    public ConvertResultDto? Result { get; set; }

    /// <summary>Atomically claims the quote. False when another execution already consumed it.</summary>
    public bool TryConsume() => Interlocked.Exchange(ref _consumed, 1) == 0;

    /// <summary>
    /// Releases the claim after a failure that submitted no orders, so the user can retry within the
    /// validity window. False when the quote was not claimed.
    /// </summary>
    public bool Release() => Interlocked.Exchange(ref _consumed, 0) == 1;
}

/// <summary>
/// In-memory quote store (PRD-001). Quotes live for their validity plus a short replay window so a
/// completed execution can be re-fetched; expired entries are swept opportunistically on every access.
/// Process-local by design: quotes expire in seconds, so a load-balanced deployment must route execute
/// back to the issuing instance (sticky routing) or move the store to Redis.
/// </summary>
public interface IConvertQuoteStore
{
    ConvertQuote Add(ConvertQuote quote);

    ConvertQuote? Find(Guid quoteId);

    /// <summary>Stores the completed execution's result so retries replay the same numbers.</summary>
    void SetResult(ConvertQuote quote, ConvertResultDto result);

    /// <summary>Removes entries that expired more than <paramref name="grace"/> ago. Returns the swept count.</summary>
    int SweepExpired(TimeSpan grace, DateTimeOffset now);
}

public sealed class ConvertQuoteStore : IConvertQuoteStore
{
    private readonly ConcurrentDictionary<Guid, ConvertQuote> _quotes = new();

    public ConvertQuote Add(ConvertQuote quote)
    {
        _quotes[quote.QuoteId] = quote;
        return quote;
    }

    public ConvertQuote? Find(Guid quoteId) => _quotes.TryGetValue(quoteId, out var quote) ? quote : null;

    public void SetResult(ConvertQuote quote, ConvertResultDto result) => quote.Result = result;

    public int SweepExpired(TimeSpan grace, DateTimeOffset now)
    {
        var swept = 0;
        foreach (var (id, quote) in _quotes)
        {
            // A stored result is kept: replays of a finished execution must still find their numbers.
            if (quote.Result is null && quote.ExpiresAt + grace < now && _quotes.TryRemove(id, out _))
            {
                swept++;
            }
        }

        return swept;
    }
}
