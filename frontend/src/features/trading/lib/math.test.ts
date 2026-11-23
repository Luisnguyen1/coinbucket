import { describe, expect, it } from 'vitest'

import {
  decimalsOfIncrement,
  feeEstimate,
  floorToIncrement,
  isMultipleOf,
  multiply,
  orderTotal,
  percentOf,
  sizeByPercent,
} from './math'

describe('trading decimal math', () => {
  it('detects tick/step multiples exactly (no float drift)', () => {
    expect(isMultipleOf('100.50', '0.01')).toBe(true)
    expect(isMultipleOf('100.505', '0.01')).toBe(false)
    expect(isMultipleOf('0.00003', '0.00001')).toBe(true)
    expect(isMultipleOf('0', '0.01')).toBe(false) // zero is not a valid multiple for validation
    expect(isMultipleOf('-5', '0.01')).toBe(false)
  })

  it('floors to the increment without rounding up', () => {
    expect(floorToIncrement('2.3456', '0.01')).toBe('2.34')
    expect(floorToIncrement('0.999999', '0.0001')).toBe('0.9999')
    expect(floorToIncrement('2', '0.1')).toBe('2')
  })

  it('counts decimals of tick/step strings', () => {
    expect(decimalsOfIncrement('0.001')).toBe(3)
    expect(decimalsOfIncrement('1')).toBe(0)
    expect(decimalsOfIncrement('0.00001')).toBe(5)
  })

  it('computes exact totals with decimal.js', () => {
    expect(orderTotal('50000.50', '0.001')).toBe('50.0005')
    expect(multiply('0.1', '0.2')).toBe('0.02')
  })

  describe('sizeByPercent quick-size buttons', () => {
    const step = '0.1'

    it('buy: spends quote balance × pct at the given price, floored to step', () => {
      // 100 USDT × 50% at 25 → 2 BTC
      expect(
        sizeByPercent({ side: 'buy', percent: 50, available: '100', price: '25', stepSize: step }),
      ).toBe('2')
      // 100 USDT × 100% at 50000 with 5-decimal step → 0.002
      expect(
        sizeByPercent({
          side: 'buy',
          percent: 100,
          available: '100',
          price: '50000',
          stepSize: '0.00001',
        }),
      ).toBe('0.002')
    })

    it('buy: floors to step when the division is not exact', () => {
      // 33.33 USDT at 10 → 3.333 → floor to 0.1 → 3.3
      expect(
        sizeByPercent({
          side: 'buy',
          percent: 33.33,
          available: '100',
          price: '10',
          stepSize: step,
        }),
      ).toBe('3.3')
    })

    it('sell: takes base balance × pct, floored to step', () => {
      expect(
        sizeByPercent({ side: 'sell', percent: 25, available: '4', price: null, stepSize: '0.01' }),
      ).toBe('1')
    })

    it('returns empty for invalid inputs', () => {
      expect(
        sizeByPercent({ side: 'buy', percent: 50, available: '100', price: null, stepSize: step }),
      ).toBe('') // buy needs a price
      expect(
        sizeByPercent({ side: 'sell', percent: 0, available: '4', price: null, stepSize: step }),
      ).toBe('')
    })
  })

  describe('ticker percent parsing + fee math (wire scale)', () => {
    it('parses changePercent as a PERCENT value (no ×100 anywhere)', () => {
      // Live payload: {"changePercent":"0.0214"} means +0.0214%.
      expect(percentOf('1.5')).toBe(1.5)
      expect(percentOf('0.0214')).toBeCloseTo(0.0214, 10)
      expect(percentOf('-0.25')).toBe(-0.25)
      expect(percentOf('0')).toBe(0)
    })

    it('parses null/empty changePercent (no trades in the 24h window) to null', () => {
      expect(percentOf(null)).toBeNull()
      expect(percentOf('')).toBeNull()
      expect(percentOf(undefined)).toBeNull()
    })

    it('converts MyFeesDto basis points for display and estimates', () => {
      // 10 bps = 0.1% displayed with 3 decimals, 0.001 fraction for estimates.
      expect((10 / 100).toFixed(3)).toBe('0.100')
      expect(feeEstimate('100', 10 / 10_000)).toBe('0.1')
    })
  })
})
