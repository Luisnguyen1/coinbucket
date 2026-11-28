import { describe, expect, it } from 'vitest'

import type { Candle } from '@/lib/api/types'

import { withLivePrice } from './live-candle'

const candle: Candle = { time: 1_760_000_000, open: 100, high: 110, low: 90, close: 105 }

describe('withLivePrice (DTL-004)', () => {
  it('moves the close to the live price', () => {
    const next = withLivePrice(candle, 108)

    expect(next).toEqual({ ...candle, close: 108 })
  })

  it('expands the high when the live price trades above the candle', () => {
    const next = withLivePrice(candle, 120)

    expect(next).toEqual({ ...candle, close: 120, high: 120 })
  })

  it('expands the low when the live price trades below the candle', () => {
    const next = withLivePrice(candle, 80)

    expect(next).toEqual({ ...candle, close: 80, low: 80 })
  })

  it('does not mutate the cached candle', () => {
    withLivePrice(candle, 120)

    expect(candle).toEqual({ time: 1_760_000_000, open: 100, high: 110, low: 90, close: 105 })
  })
})
