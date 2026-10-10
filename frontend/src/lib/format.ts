const EMPTY = '—'

type Nullable<T> = T | null | undefined

const usdCompact = new Intl.NumberFormat('en-US', {
  style: 'currency',
  currency: 'USD',
  notation: 'compact',
  minimumFractionDigits: 0,
  maximumFractionDigits: 2,
})

const numberCompact = new Intl.NumberFormat('en-US', {
  notation: 'compact',
  maximumFractionDigits: 2,
})

/**
 * Formats a USD price with precision that adapts to magnitude:
 * $67,123.45 · $1.0002 · $0.00001234
 */
export function formatUsd(value: Nullable<number>): string {
  if (value == null || !Number.isFinite(value)) return EMPTY
  const abs = Math.abs(value)
  const options: Intl.NumberFormatOptions =
    abs >= 1
      ? { minimumFractionDigits: 2, maximumFractionDigits: 2 }
      : abs === 0
        ? { minimumFractionDigits: 2, maximumFractionDigits: 2 }
        : { minimumSignificantDigits: 2, maximumSignificantDigits: 4 }
  return new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD', ...options }).format(
    value,
  )
}

/** $1.23T, $456.7B, $12.3M */
export function formatCompactUsd(value: Nullable<number>): string {
  if (value == null || !Number.isFinite(value)) return EMPTY
  return usdCompact.format(value)
}

/** 19.7M, 21M — for supplies and counts. */
export function formatCompactNumber(value: Nullable<number>): string {
  if (value == null || !Number.isFinite(value)) return EMPTY
  return numberCompact.format(value)
}

/** Signed percentage: +2.35%, -0.40%, 0.00% */
export function formatPercent(value: Nullable<number>, fractionDigits = 2): string {
  if (value == null || !Number.isFinite(value)) return EMPTY
  const sign = value > 0 ? '+' : ''
  return `${sign}${value.toFixed(fractionDigits)}%`
}

export function formatDate(value: Nullable<string>): string {
  if (!value) return EMPTY
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return EMPTY
  return date.toLocaleDateString('en-US', { year: 'numeric', month: 'short', day: 'numeric' })
}

/** Direction of a change, used for coloring. */
export function trendOf(value: Nullable<number>): 'up' | 'down' | 'flat' {
  if (value == null || value === 0 || !Number.isFinite(value)) return 'flat'
  return value > 0 ? 'up' : 'down'
}
