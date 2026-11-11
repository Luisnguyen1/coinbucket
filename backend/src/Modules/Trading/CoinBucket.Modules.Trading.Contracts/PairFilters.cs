namespace CoinBucket.Modules.Trading.Contracts;

/// <summary>
/// Pre-trade validation filters for a trading pair (TRD-001/TRD-002). Orders must satisfy these before a
/// command is submitted to the engine; the engine asserts the same rules internally in scaled units.
/// Amounts are decimal at this boundary; the API layer serializes them as strings (ADR-0005).
/// </summary>
public sealed record PairFilters(string Pair, decimal TickSize, decimal StepSize, decimal MinNotional);
