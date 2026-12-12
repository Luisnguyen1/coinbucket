import { describe, expect, it } from 'vitest'

import { convertFromUsd, FX_RATES } from './currency'
import {
  formatCompactCurrency,
  formatCompactNumber,
  formatDate,
  formatDecimal,
  formatNumber,
  formatPercent,
  formatUsdString,
  formatPrice,
  trendOf,
} from './format'

describe('formatPrice', () => {
  it('uses 2 decimals for prices >= 1 (USD, en-US)', () => {
    expect(formatPrice(67123.456)).toBe('$67,123.46')
    expect(formatPrice(1)).toBe('$1.00')
  })

  it('keeps significant digits for sub-dollar prices', () => {
    expect(formatPrice(0.5)).toBe('$0.50')
    expect(formatPrice(0.00001234)).toBe('$0.00001234')
  })

  it('renders a dash for missing values', () => {
    expect(formatPrice(null)).toBe('—')
    expect(formatPrice(undefined)).toBe('—')
    expect(formatPrice(Number.NaN)).toBe('—')
  })

  it('formats VND per vi-VN CLDR: dot thousands, zero decimals, ₫ suffix', () => {
    // vi-VN joins number and symbol with a non-breaking space (U+00A0).
    expect(formatPrice(1_765_346_735, 'VND', 'vi-VN')).toBe('1.765.346.735\u00A0₫')
    expect(formatPrice(999.5, 'VND', 'vi-VN')).toBe('1.000\u00A0₫')
  })

  it('formats EUR in both locales', () => {
    expect(formatPrice(57_746.17, 'EUR', 'en-US')).toBe('€57,746.17')
    expect(formatPrice(57_746.17, 'EUR', 'vi-VN')).toBe('57.746,17\u00A0€')
  })
})

describe('formatCompactCurrency', () => {
  it('abbreviates large amounts', () => {
    expect(formatCompactCurrency(1_234_000_000_000)).toBe('$1.23T')
    expect(formatCompactCurrency(456_700_000)).toBe('$456.7M')
  })
})

describe('formatCompactNumber', () => {
  it('abbreviates supplies', () => {
    expect(formatCompactNumber(21_000_000)).toBe('21M')
    expect(formatCompactNumber(19_700_000, 'vi-VN')).toBe('19,7\u00A0Tr')
    expect(formatCompactNumber(null)).toBe('—')
  })
})

describe('formatNumber', () => {
  it('groups thousands per locale', () => {
    expect(formatNumber(2_468)).toBe('2,468')
    expect(formatNumber(2_468, 'vi-VN')).toBe('2.468')
  })
})

describe('formatUsdString', () => {
  it('formats API decimal strings as USD', () => {
    expect(formatUsdString('5000')).toBe('$5,000.00')
    expect(formatUsdString('1234.5', 'vi-VN')).toBe('1.234,50\u00A0US$')
  })

  it('renders a dash for missing or blank caps', () => {
    expect(formatUsdString(null)).toBe('—')
    expect(formatUsdString('  ')).toBe('—')
    expect(formatUsdString('not-a-number')).toBe('—')
  })
})

describe('formatPercent', () => {
  it('adds a sign for positive values', () => {
    expect(formatPercent(2.345, 2, 'en-US')).toBe('+2.35%')
    expect(formatPercent(-0.4, 2, 'en-US')).toBe('-0.40%')
    expect(formatPercent(0, 2, 'en-US')).toBe('0.00%')
  })

  it('drops the sign when the value rounds to zero', () => {
    expect(formatPercent(-0.001, 2, 'en-US')).toBe('0.00%')
    expect(formatPercent(0.004, 2, 'en-US')).toBe('0.00%')
  })

  it('follows the locale decimal separator', () => {
    expect(formatPercent(11.912, 2, 'vi-VN')).toBe('+11,91%')
    expect(formatPercent(-0.4, 2, 'vi-VN')).toBe('-0,40%')
    expect(formatDecimal(31.28, 2, 'vi-VN')).toBe('31,28')
    expect(formatDecimal(1, 2, 'en-US')).toBe('1.00')
  })
})

describe('formatDate', () => {
  it('formats per locale', () => {
    expect(formatDate('2024-11-05T12:00:00Z')).toBe('Nov 5, 2024')
    expect(formatDate('2024-11-05T12:00:00Z', 'vi-VN')).toBe('5 thg 11, 2024')
    expect(formatDate(null)).toBe('—')
  })
})

describe('convertFromUsd', () => {
  it('converts USD amounts with the reference rates', () => {
    expect(convertFromUsd(100, 'USD')).toBe(100)
    expect(convertFromUsd(100, 'VND')).toBe(100 * FX_RATES.VND)
    expect(convertFromUsd(100, 'EUR')).toBe(86)
  })
})

describe('trendOf', () => {
  it('classifies direction', () => {
    expect(trendOf(1)).toBe('up')
    expect(trendOf(-1)).toBe('down')
    expect(trendOf(0)).toBe('flat')
    expect(trendOf(null)).toBe('flat')
  })

  it('treats a change that displays as 0.00% as flat', () => {
    expect(trendOf(-0.001)).toBe('flat')
    expect(trendOf(0.004)).toBe('flat')
    expect(trendOf(-0.006)).toBe('down')
    expect(trendOf(0.006)).toBe('up')
  })
})
