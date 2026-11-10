import { describe, expect, it } from 'vitest'

import {
  formatCompactNumber,
  formatCompactUsd,
  formatDateTime,
  formatPercent,
  formatUsd,
  trendOf,
} from './format'

describe('formatUsd', () => {
  it('uses 2 decimals for prices >= 1', () => {
    expect(formatUsd(67123.456)).toBe('$67,123.46')
    expect(formatUsd(1)).toBe('$1.00')
  })

  it('keeps significant digits for sub-dollar prices', () => {
    expect(formatUsd(0.5)).toBe('$0.50')
    expect(formatUsd(0.00001234)).toBe('$0.00001234')
  })

  it('renders a dash for missing values', () => {
    expect(formatUsd(null)).toBe('—')
    expect(formatUsd(undefined)).toBe('—')
    expect(formatUsd(Number.NaN)).toBe('—')
  })
})

describe('formatCompactUsd', () => {
  it('abbreviates large amounts', () => {
    expect(formatCompactUsd(1_234_000_000_000)).toBe('$1.23T')
    expect(formatCompactUsd(456_700_000)).toBe('$456.7M')
  })
})

describe('formatCompactNumber', () => {
  it('abbreviates supplies', () => {
    expect(formatCompactNumber(21_000_000)).toBe('21M')
    expect(formatCompactNumber(null)).toBe('—')
  })
})

describe('formatPercent', () => {
  it('adds a sign for positive values', () => {
    expect(formatPercent(2.345)).toBe('+2.35%')
    expect(formatPercent(-0.4)).toBe('-0.40%')
    expect(formatPercent(0)).toBe('0.00%')
  })
})

describe('formatDateTime', () => {
  it('formats in the requested time zone', () => {
    const value = '2026-01-02T03:04:05Z'
    expect(formatDateTime(value, 'UTC')).toBe('Jan 2, 2026, 3:04 AM')
    expect(formatDateTime(value, 'Asia/Ho_Chi_Minh')).toBe('Jan 2, 2026, 10:04 AM')
  })

  it('falls back to the browser zone for an unknown time zone', () => {
    expect(formatDateTime('2026-01-02T03:04:05Z', 'Mars/Olympus')).not.toBe('—')
  })

  it('returns a dash for missing or invalid values', () => {
    expect(formatDateTime(null)).toBe('—')
    expect(formatDateTime('not-a-date')).toBe('—')
  })
})

describe('trendOf', () => {
  it('classifies direction', () => {
    expect(trendOf(1)).toBe('up')
    expect(trendOf(-1)).toBe('down')
    expect(trendOf(0)).toBe('flat')
    expect(trendOf(null)).toBe('flat')
  })
})
