import Decimal from 'decimal.js'
import type { UTCTimestamp } from 'lightweight-charts'

import type { PublicTrade, TradingCandle, TradingInterval } from '../api/types'

/** Terminal interval switcher options (chart header). */
export const TRADING_INTERVALS: TradingInterval[] = ['1m', '5m', '15m', '1h', '4h', '1d']

/** Interval length in seconds (UTC buckets — unix-seconds truncation). */
export const INTERVAL_SECONDS: Record<TradingInterval, number> = {
  '1m': 60,
  '5m': 300,
  '15m': 900,
  '1h': 3_600,
  '4h': 14_400,
  '1d': 86_400,
}

/** Trade timestamps arrive as ISO-8601 strings; keep unix-ms numbers working too. */
export function toMillis(timestamp: string | number): number {
  return typeof timestamp === 'number' ? timestamp : Date.parse(timestamp)
}

/** Bucket start (unix seconds) a trade timestamp (ISO string or unix ms) falls into. */
export function bucketOf(timestamp: string | number, interval: TradingInterval): number {
  const seconds = Math.floor(toMillis(timestamp) / 1000)
  return Math.floor(seconds / INTERVAL_SECONDS[interval]) * INTERVAL_SECONDS[interval]
}

/** CandleDto.openTime is unix MILLISECONDS; lightweight-charts wants unix SECONDS. */
export function candleSeconds(candle: TradingCandle): number {
  return Math.floor(candle.openTime / 1000)
}

/**
 * Merges a live trade into the candle list (pure — returns the same array
 * reference when nothing applies, a new one otherwise):
 * - trade newer than the last bucket → append a fresh candle
 * - trade inside the last bucket → update OHLCV in place (copy of last candle)
 * - trade older than the last bucket → ignore (REST history already covers it)
 */
export function mergeTradeIntoCandles(
  candles: TradingCandle[],
  trade: PublicTrade,
  interval: TradingInterval,
): TradingCandle[] {
  if (candles.length === 0) return candles
  const last = candles[candles.length - 1]!
  const lastBucket = candleSeconds(last)
  const bucket = bucketOf(trade.timestamp, interval)

  if (bucket > lastBucket) {
    return [
      ...candles,
      {
        openTime: bucket * 1000,
        open: trade.price,
        high: trade.price,
        low: trade.price,
        close: trade.price,
        volumeBase: trade.quantity,
      },
    ]
  }

  if (bucket === lastBucket) {
    const high = Decimal.max(new Decimal(last.high), new Decimal(trade.price)).toFixed()
    const low = Decimal.min(new Decimal(last.low), new Decimal(trade.price)).toFixed()
    const volume = new Decimal(last.volumeBase).plus(new Decimal(trade.quantity)).toFixed()
    return [...candles.slice(0, -1), { ...last, high, low, close: trade.price, volumeBase: volume }]
  }

  return candles
}

/** lightweight-charts needs numbers; convert decimal strings at this boundary only. */
export function toChartCandles(candles: TradingCandle[]): {
  time: UTCTimestamp
  open: number
  high: number
  low: number
  close: number
}[] {
  return candles.map((c) => ({
    time: candleSeconds(c) as UTCTimestamp,
    open: Number(c.open),
    high: Number(c.high),
    low: Number(c.low),
    close: Number(c.close),
  }))
}
