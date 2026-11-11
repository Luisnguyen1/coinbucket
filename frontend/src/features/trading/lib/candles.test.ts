import { describe, expect, it } from 'vitest'

import type { PublicTrade, TradingCandle } from '../api/types'
import { bucketOf, mergeTradeIntoCandles } from './candles'

const CANDLES: TradingCandle[] = [
  { time: 0, open: '10', high: '11', low: '9', close: '10.5', volume: '5' },
  { time: 60, open: '10.5', high: '12', low: '10', close: '11', volume: '7' },
]

function trade(price: string, quantity: string, timestampMs: number): PublicTrade {
  return { id: `t-${timestampMs}-${price}`, price, quantity, side: 'buy', timestamp: timestampMs }
}

describe('live candle merging', () => {
  it('buckets trade timestamps into interval starts', () => {
    // 1m interval: 00:01:30 → bucket 60; 00:02:00 → bucket 120.
    expect(bucketOf(90_000, '1m')).toBe(60)
    expect(bucketOf(120_000, '1m')).toBe(120)
    expect(bucketOf(3_600_000, '1h')).toBe(3_600)
  })

  it('merges a trade into the current bucket (H/L/C/V update)', () => {
    const merged = mergeTradeIntoCandles(CANDLES, trade('13', '2', 90_000), '1m')
    expect(merged).toHaveLength(2)
    const last = merged[1]!
    expect(last.close).toBe('13')
    expect(last.high).toBe('13')
    expect(last.low).toBe('10')
    expect(last.volume).toBe('9') // 7 + 2, exact decimal addition
    // Prior candle untouched.
    expect(merged[0]).toBe(CANDLES[0])
  })

  it('appends a fresh candle when the trade opens a new bucket', () => {
    const merged = mergeTradeIntoCandles(CANDLES, trade('9.5', '1', 125_000), '1m')
    expect(merged).toHaveLength(3)
    const fresh = merged[2]!
    expect(fresh.time).toBe(120)
    expect(fresh.open).toBe('9.5')
    expect(fresh.high).toBe('9.5')
    expect(fresh.low).toBe('9.5')
    expect(fresh.close).toBe('9.5')
    expect(fresh.volume).toBe('1')
  })

  it('ignores trades older than the last bucket (history owns them)', () => {
    expect(mergeTradeIntoCandles(CANDLES, trade('10.9', '1', 30_000), '1m')).toBe(CANDLES)
  })

  it('keeps the reference for empty candles', () => {
    expect(mergeTradeIntoCandles([], trade('1', '1', 0), '1m')).toEqual([])
  })
})
