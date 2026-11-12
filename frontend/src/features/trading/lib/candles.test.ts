import { describe, expect, it } from 'vitest'

import type { PublicTrade, TradingCandle } from '../api/types'
import { bucketOf, candleSeconds, mergeTradeIntoCandles, toChartCandles } from './candles'

/** Wire trade timestamps are ISO-8601 strings; anchor candles to the same epoch. */
const ISO_BASE = Date.UTC(2026, 10, 11, 0, 0, 0)
function iso(msOffset: number): string {
  return new Date(ISO_BASE + msOffset).toISOString()
}

// CandleDto: openTime is unix MILLISECONDS; volumes live in volumeBase.
const CANDLES: TradingCandle[] = [
  { openTime: ISO_BASE, open: '10', high: '11', low: '9', close: '10.5', volumeBase: '5' },
  {
    openTime: ISO_BASE + 60_000,
    open: '10.5',
    high: '12',
    low: '10',
    close: '11',
    volumeBase: '7',
  },
]

function trade(price: string, quantity: string, timestamp: string): PublicTrade {
  return { id: `t-${timestamp}-${price}`, price, quantity, side: 'buy', timestamp }
}

describe('live candle merging', () => {
  it('buckets trade timestamps (ISO string or unix ms) into interval starts', () => {
    // 1m interval, ISO-anchored: +01:30 → bucket +60; +02:00 → bucket +120.
    const base = ISO_BASE / 1000
    expect(bucketOf(90_000, '1m')).toBe(60) // epoch-anchored numeric case
    expect(bucketOf(iso(90_000), '1m')).toBe(base + 60)
    expect(bucketOf(iso(120_000), '1m')).toBe(base + 120)
    expect(bucketOf(3_600_000, '1h')).toBe(3_600)
  })

  it('merges a trade into the current bucket (H/L/C/V update)', () => {
    const merged = mergeTradeIntoCandles(CANDLES, trade('13', '2', iso(90_000)), '1m')
    expect(merged).toHaveLength(2)
    const last = merged[1]!
    expect(last.close).toBe('13')
    expect(last.high).toBe('13')
    expect(last.low).toBe('10')
    expect(last.volumeBase).toBe('9') // 7 + 2, exact decimal addition
    // Prior candle untouched.
    expect(merged[0]).toBe(CANDLES[0])
  })

  it('appends a fresh candle when the trade opens a new bucket', () => {
    const merged = mergeTradeIntoCandles(CANDLES, trade('9.5', '1', iso(125_000)), '1m')
    expect(merged).toHaveLength(3)
    const fresh = merged[2]!
    expect(fresh.openTime).toBe(ISO_BASE + 120_000) // unix ms bucket start
    expect(fresh.open).toBe('9.5')
    expect(fresh.high).toBe('9.5')
    expect(fresh.low).toBe('9.5')
    expect(fresh.close).toBe('9.5')
    expect(fresh.volumeBase).toBe('1')
  })

  it('ignores trades older than the last bucket (history owns them)', () => {
    expect(mergeTradeIntoCandles(CANDLES, trade('10.9', '1', iso(30_000)), '1m')).toBe(CANDLES)
  })

  it('keeps the reference for empty candles', () => {
    expect(mergeTradeIntoCandles([], trade('1', '1', iso(0)), '1m')).toEqual([])
  })

  it('converts ms openTime to unix-seconds chart times at the boundary', () => {
    const chart = toChartCandles(CANDLES)
    expect(chart.map((c) => c.time)).toEqual([ISO_BASE / 1000, ISO_BASE / 1000 + 60])
    expect(chart[1]).toMatchObject({ open: 10.5, high: 12, low: 10, close: 11 })
    expect(candleSeconds(CANDLES[1]!)).toBe(ISO_BASE / 1000 + 60)
  })
})
