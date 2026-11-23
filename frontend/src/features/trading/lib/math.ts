import Decimal from 'decimal.js'

import type { OrderSide, TradingPair } from '../api/types'

/**
 * Decimal math for the trading terminal. Every wire value is a string; every
 * computation goes through decimal.js — floats only ever appear at the chart
 * boundary (lightweight-charts requires numbers) and the display formatter.
 */

Decimal.set({ precision: 40, rounding: Decimal.ROUND_FLOOR })

/** Parses a wire string; null for empty/invalid input instead of NaN-style traps. */
export function dec(value: string | number | null | undefined): Decimal | null {
  if (value === null || value === undefined || value === '') return null
  try {
    const d = new Decimal(value)
    return d.isFinite() ? d : null
  } catch {
    return null
  }
}

export function isPositive(value: string | null | undefined): boolean {
  const d = dec(value)
  return d !== null && d.gt(0)
}

/**
 * Parses `TickerDto.changePercent` for display. The wire value is a PERCENT
 * ("1.5" = +1.5%, "-0.25" = -0.25%) — NOT a fraction — so the display math is
 * `formatPercent(percentOf(v))` with no ×100. Null/empty (no trades in the 24h
 * window) parses to null.
 */
export function percentOf(value: string | null | undefined): number | null {
  const d = dec(value)
  return d === null ? null : d.toNumber()
}

/** Number of decimal places implied by a tick/step string ("0.001" → 3, "1" → 0). */
export function decimalsOfIncrement(increment: string): number {
  const d = dec(increment)
  if (!d || d.lte(0)) return 8
  const s = d.toFixed()
  const dot = s.indexOf('.')
  return dot === -1 ? 0 : s.length - dot - 1
}

/** True when value is a positive exact multiple of the increment (tick/step check). */
export function isMultipleOf(value: string, increment: string): boolean {
  const v = dec(value)
  const step = dec(increment)
  if (!v || !step || step.lte(0) || !v.gt(0)) return false
  return v.div(step).isInteger()
}

/** Rounds DOWN to the nearest multiple of the increment (never round up an order). */
export function floorToIncrement(value: string, increment: string): string {
  const v = dec(value)
  const step = dec(increment)
  if (!v || !step || step.lte(0)) return value
  return v.div(step).floor().mul(step).toFixed()
}

/** value * multiplier as a plain string. */
export function multiply(value: string, multiplier: string): string {
  const a = dec(value)
  const b = dec(multiplier)
  if (!a || !b) return ''
  return a.mul(b).toFixed()
}

/** Order value in the quote asset (price × quantity). */
export function orderTotal(price: string, quantity: string): string {
  return multiply(price, quantity)
}

/** Fixed-precision string of a wire value (no rounding surprises — truncates). */
export function toFixed(value: string, decimals: number): string {
  const d = dec(value)
  return d ? d.toDecimalPlaces(decimals, Decimal.ROUND_FLOOR).toFixed() : ''
}

/**
 * Sizes an order from a percentage of the spendable balance, mirroring the
 * 25/50/75/100% quick-size buttons.
 * - Buy: spend `available × pct` of the quote asset → quantity = spend / price
 *   (price = order price for limit, best ask for market), floored to stepSize.
 * - Sell: sell `available × pct` of the base asset, floored to stepSize.
 */
export function sizeByPercent(input: {
  side: OrderSide
  percent: number
  available: string
  /** Required for buy sizing; ignored for sell. */
  price: string | null
  stepSize: string
}): string {
  const available = dec(input.available)
  const step = dec(input.stepSize)
  if (!available || !step || step.lte(0) || input.percent <= 0 || input.percent > 100) return ''
  const fraction = available.mul(input.percent).div(100)

  let raw: Decimal
  if (input.side === 'sell') {
    raw = fraction
  } else {
    const price = dec(input.price)
    if (!price || price.lte(0)) return ''
    raw = fraction.div(price)
  }
  return raw.div(step).floor().mul(step).toFixed()
}

/**
 * Fee estimate for the order total. `rate` is a FRACTION (0.001 = 0.1%);
 * `MyFeesDto` carries integer basis points — pass `makerBps / 10_000`.
 */
export function feeEstimate(total: string, rate: number): string {
  const t = dec(total)
  if (!t) return ''
  return t.mul(rate).toFixed()
}

/** Price/qty increment helpers bound to a pair. */
export function pairFormatters(pair: TradingPair) {
  const priceDecimals = decimalsOfIncrement(pair.tickSize)
  const qtyDecimals = decimalsOfIncrement(pair.stepSize)
  return { priceDecimals, qtyDecimals }
}
