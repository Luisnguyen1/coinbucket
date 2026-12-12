import { useMemo } from 'react'
import { useTranslation } from 'react-i18next'

import {
  convertFromUsd,
  currentFxRates,
  useCurrencyStore,
  useDisplayCurrency,
  type DisplayCurrency,
} from './currency'
import { i18n, localeOf } from './i18n'

export const EMPTY = '—'

type Nullable<T> = T | null | undefined
type Locale = 'vi-VN' | 'en-US'

/** The UI language decides decimal and thousands separators for every number we print. */
function currentLocale(): Locale {
  return localeOf(i18n.language)
}

/**
 * Formatting engine. Pure functions take explicit currency/locale; components use
 * `useFormat()` so every price, market cap and volume re-renders when the active
 * language or display currency changes. All monetary inputs are USD amounts.
 */

/** Formats an amount (already in `currency`) with precision adapted to magnitude. */
export function formatPrice(
  value: Nullable<number>,
  currency: DisplayCurrency = 'USD',
  locale: Locale = 'en-US',
): string {
  if (value == null || !Number.isFinite(value)) return EMPTY
  const abs = Math.abs(value)
  const options: Intl.NumberFormatOptions = { style: 'currency', currency }
  if (currency === 'VND') {
    // Vietnamese đồng has no practical sub-unit: dot thousands, zero decimals ("1.500.000 ₫").
    options.maximumFractionDigits = 0
  } else if (abs >= 1 || abs === 0) {
    options.minimumFractionDigits = 2
    options.maximumFractionDigits = 2
  } else {
    options.minimumSignificantDigits = 2
    options.maximumSignificantDigits = 4
  }
  return new Intl.NumberFormat(locale, options).format(value)
}

/** Abbreviates a monetary amount: $1.23T · €456.7M · 1,32 NT ₫ (vi-VN CLDR). */
export function formatCompactCurrency(
  value: Nullable<number>,
  currency: DisplayCurrency = 'USD',
  locale: Locale = 'en-US',
): string {
  if (value == null || !Number.isFinite(value)) return EMPTY
  return new Intl.NumberFormat(locale, {
    style: 'currency',
    currency,
    notation: 'compact',
    minimumFractionDigits: 0,
    maximumFractionDigits: 2,
  }).format(value)
}

/** Abbreviates counts and supplies: 19.7M / 19,7 Tr — never currency-aware. */
export function formatCompactNumber(value: Nullable<number>, locale: Locale = 'en-US'): string {
  if (value == null || !Number.isFinite(value)) return EMPTY
  return new Intl.NumberFormat(locale, { notation: 'compact', maximumFractionDigits: 2 }).format(
    value,
  )
}

/**
 * Signed percentage: +2.35%, −0.40% — separator follows the active locale (+11,91% in vi).
 * A value that rounds to zero drops the sign: "-0,00%" reads as a loss that is not there.
 */
export function formatPercent(
  value: Nullable<number>,
  fractionDigits = 2,
  locale: Locale = currentLocale(),
): string {
  if (value == null || !Number.isFinite(value)) return EMPTY
  const rounded = Number(value.toFixed(fractionDigits))
  const body = new Intl.NumberFormat(locale, {
    minimumFractionDigits: fractionDigits,
    maximumFractionDigits: fractionDigits,
  }).format(rounded === 0 ? 0 : rounded)
  if (rounded === 0) return `${body}%`
  const sign = rounded > 0 ? '+' : ''
  return `${sign}${body}%`
}

/** Unsigned decimal with locale separators: 31,28 / 1,00 / 0,003122. */
export function formatDecimal(
  value: Nullable<number>,
  fractionDigits = 2,
  locale: Locale = currentLocale(),
): string {
  if (value == null || !Number.isFinite(value)) return EMPTY
  return new Intl.NumberFormat(locale, {
    minimumFractionDigits: fractionDigits,
    maximumFractionDigits: fractionDigits,
  }).format(value)
}

export function formatDate(
  value: Nullable<string>,
  locale: Locale = 'en-US',
  timeZone?: string,
): string {
  if (!value) return EMPTY
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return EMPTY
  return date.toLocaleDateString(locale, {
    year: 'numeric',
    month: 'short',
    day: 'numeric',
    ...(timeZone ? { timeZone } : {}),
  })
}

/** Locale date + 24h time: Nov 5, 2026, 14:32 / 5 thg 11, 2026 14:32. */
export function formatDateTime(
  value: Nullable<string>,
  locale: Locale = 'en-US',
  timeZone?: string,
): string {
  if (!value) return EMPTY
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return EMPTY
  return `${formatDate(value, locale, timeZone)} ${date.toLocaleTimeString(locale, {
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
    ...(timeZone ? { timeZone } : {}),
  })}`
}

/** Locale 24h clock: 14:32:05 / 14:32:05. */
export function formatTime(
  value: Nullable<string | Date>,
  locale: Locale = 'en-US',
  timeZone?: string,
): string {
  if (!value) return EMPTY
  const date = value instanceof Date ? value : new Date(value)
  if (Number.isNaN(date.getTime())) return EMPTY
  return date.toLocaleTimeString(locale, {
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
    hour12: false,
    ...(timeZone ? { timeZone } : {}),
  })
}

/** Relative time from now: "2 minutes ago" / "2 phút trước". */
export function formatRelativeTime(value: Nullable<string>, locale: Locale = 'en-US'): string {
  if (!value) return EMPTY
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return EMPTY
  const diffMs = date.getTime() - Date.now()
  const diffSeconds = Math.round(diffMs / 1000)
  const rtf = new Intl.RelativeTimeFormat(locale, { numeric: 'auto' })
  const absSeconds = Math.abs(diffSeconds)
  if (absSeconds < 60) return rtf.format(diffSeconds, 'second')
  const diffMinutes = Math.round(diffSeconds / 60)
  if (Math.abs(diffMinutes) < 60) return rtf.format(diffMinutes, 'minute')
  const diffHours = Math.round(diffMinutes / 60)
  if (Math.abs(diffHours) < 24) return rtf.format(diffHours, 'hour')
  const diffDays = Math.round(diffHours / 24)
  if (Math.abs(diffDays) < 30) return rtf.format(diffDays, 'day')
  const diffMonths = Math.round(diffDays / 30)
  if (Math.abs(diffMonths) < 12) return rtf.format(diffMonths, 'month')
  return rtf.format(Math.round(diffMonths / 12), 'year')
}

/** Locale-aware exact integer with grouping: 2,468 / 2.468. */
export function formatNumber(value: Nullable<number>, locale: Locale = 'en-US'): string {
  if (value == null || !Number.isFinite(value)) return EMPTY
  return new Intl.NumberFormat(locale, { maximumFractionDigits: 0 }).format(value)
}

/**
 * Formats an invariant decimal string from the KYC limits API as USD: "5000" → $5,000.00.
 * The API sends strings to avoid float drift; limits stay small enough for a safe Number cast here.
 */
export function formatUsdString(value: Nullable<string>, locale: Locale = 'en-US'): string {
  if (value == null || value.trim() === '') return EMPTY
  const amount = Number(value)
  if (!Number.isFinite(amount)) return EMPTY
  return new Intl.NumberFormat(locale, {
    style: 'currency',
    currency: 'USD',
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(amount)
}
/** Direction of a change, used for coloring. A change that displays as 0.00% is flat. */
export function trendOf(value: Nullable<number>): 'up' | 'down' | 'flat' {
  if (value == null || !Number.isFinite(value) || Math.abs(value) < 0.005) return 'flat'
  return value > 0 ? 'up' : 'down'
}

/** Locale-bound, currency-bound formatters for components. Inputs are USD amounts. */
export type Formatters = {
  /** Exact price: $67,123.45 · 1.765.346.735 ₫ */
  price: (valueUsd: Nullable<number>) => string
  /** Abbreviated money: $1.32T · 34,72 NT ₫ */
  compactCurrency: (valueUsd: Nullable<number>) => string
  /** Abbreviated counts/supplies: 19.7M */
  compactNumber: (value: Nullable<number>) => string
  /** Exact grouped integer: 2,468 */
  number: (value: Nullable<number>) => string
  /** Signed percent: +2.35% */
  percent: (value: Nullable<number>, fractionDigits?: number) => string
  /** Locale date: Nov 5, 2026 / 5 thg 11, 2026 */
  date: (value: Nullable<string>) => string
  /** Locale date + 24h time: Nov 5, 2026, 14:32 */
  dateTime: (value: Nullable<string>) => string
  /** Locale 24h clock: 14:32:05 */
  time: (value: Nullable<string | Date>) => string
  /** Relative time: "2 minutes ago" / "2 phút trước" */
  relativeTime: (value: Nullable<string>) => string
}

export function useFormat(timeZone?: string): Formatters {
  const currency = useDisplayCurrency()
  // Live FX rates replace the bundled snapshot via setFxRates, which bumps fxVersion to
  // re-render this hook; the fresh `rates` object then invalidates the memo below.
  useCurrencyStore((s) => s.fxVersion)
  const rates = currentFxRates()
  const { i18n } = useTranslation()
  const locale = localeOf(i18n.language)

  return useMemo(() => {
    const money = (valueUsd: number) => convertFromUsd(valueUsd, currency, rates)
    return {
      price: (valueUsd) =>
        valueUsd == null || !Number.isFinite(valueUsd)
          ? EMPTY
          : formatPrice(money(valueUsd), currency, locale),
      compactCurrency: (valueUsd) =>
        valueUsd == null || !Number.isFinite(valueUsd)
          ? EMPTY
          : formatCompactCurrency(money(valueUsd), currency, locale),
      compactNumber: (value) => formatCompactNumber(value, locale),
      number: (value) => formatNumber(value, locale),
      percent: (value, fractionDigits) => formatPercent(value, fractionDigits, locale),
      date: (value) => formatDate(value, locale, timeZone),
      dateTime: (value) => formatDateTime(value, locale, timeZone),
      time: (value) => formatTime(value, locale, timeZone),
      relativeTime: (value) => formatRelativeTime(value, locale),
    }
  }, [currency, locale, rates, timeZone])
}
