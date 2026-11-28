import type { Candle } from '@/lib/api/types'

/**
 * DTL-004: folds a live ticker price into the candle currently forming. The close follows the
 * price and the high/low expand so the wick always contains it; earlier candles are untouched.
 */
export function withLivePrice(candle: Candle, price: number): Candle {
  return {
    ...candle,
    close: price,
    high: Math.max(candle.high, price),
    low: Math.min(candle.low, price),
  }
}
