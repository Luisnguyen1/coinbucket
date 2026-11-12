namespace CoinBucket.Modules.Trading.Application.Convert;

/// <summary>
/// Convert (instant swap) tuning (PRD-001). Bound from <c>TradingEngine:Convert</c> by the module's
/// Infrastructure registration so Application-layer handlers can read it without referencing Infrastructure.
/// </summary>
public sealed class ConvertQuoteOptions
{
    public const string SectionName = "TradingEngine:Convert";

    /// <summary>How long a convert quote stays executable (acceptance criteria: N seconds, default 15).</summary>
    public int QuoteValiditySeconds { get; set; } = 15;

    /// <summary>
    /// Maximum tolerated difference between the quoted output and a fresh walk of the book at execution
    /// (percent). Beyond it the execution is refused before any order is submitted.
    /// </summary>
    public decimal SlippageTolerancePercent { get; set; } = 0.5m;

    /// <summary>How long finished quotes stay replayable before the store sweeps them.</summary>
    public int ResultGraceSeconds { get; set; } = 600;
}
