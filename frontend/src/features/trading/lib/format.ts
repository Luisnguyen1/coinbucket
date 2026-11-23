import { useMemo } from 'react'
import { useTranslation } from 'react-i18next'

import { EMPTY } from '@/lib/format'
import { localeOf } from '@/lib/i18n'

/**
 * Terminal-local number formatting. Pair-quoted prices and quantities are NOT
 * USD (no display-currency conversion here) — they render in the pair's quote
 * currency with fixed decimals driven by tickSize/stepSize, tabular numerals
 * everywhere (body-level `font-feature-settings`).
 */

type Locale = 'vi-VN' | 'en-US'

function fixed(value: string | null | undefined, decimals: number, locale: Locale): string {
  if (value === null || value === undefined || value === '') return EMPTY
  const n = Number(value)
  if (!Number.isFinite(n)) return EMPTY
  return new Intl.NumberFormat(locale, {
    minimumFractionDigits: decimals,
    maximumFractionDigits: decimals,
  }).format(n)
}

function compact(value: string | null | undefined, locale: Locale): string {
  if (value === null || value === undefined || value === '') return EMPTY
  const n = Number(value)
  if (!Number.isFinite(n)) return EMPTY
  return new Intl.NumberFormat(locale, { notation: 'compact', maximumFractionDigits: 2 }).format(n)
}

/**
 * hh:mm:ss of a trade timestamp, locale 24h. The wire value is an ISO-8601
 * STRING (e.g. "2026-11-11T23:48:52.2115965+00:00"); unix-ms numbers are still
 * accepted for callers that hold epoch values.
 */
export function tradeTime(timestamp: string | number, locale: Locale): string {
  return new Date(timestamp).toLocaleTimeString(locale, {
    hour: '2-digit',
    minute: '2-digit',
    second: '2-digit',
    hour12: false,
  })
}

export function useTerminalFormat() {
  const { i18n } = useTranslation()
  const locale = localeOf(i18n.language)

  return useMemo(
    () => ({
      locale,
      /** Wire string → grouped, fixed-decimals amount. */
      amount: (value: string | null | undefined, decimals: number) =>
        fixed(value, decimals, locale),
      /** Wire string → abbreviated volume. */
      compact: (value: string | null | undefined) => compact(value, locale),
      /** Trade timestamp (ISO string or unix ms) → hh:mm:ss. */
      time: (timestamp: string | number) => tradeTime(timestamp, locale),
      /** ISO timestamp → short locale date-time. */
      dateTime: (iso: string) => {
        const date = new Date(iso)
        return Number.isNaN(date.getTime())
          ? '—'
          : date.toLocaleString(locale, {
              year: 'numeric',
              month: 'short',
              day: 'numeric',
              hour: '2-digit',
              minute: '2-digit',
              hour12: false,
            })
      },
    }),
    [locale],
  )
}
