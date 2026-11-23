import { create } from 'zustand'

/**
 * Display-currency preference. Prices arrive from the API denominated in USD; the display
 * layer converts into the user's chosen currency via the reference rates below.
 *
 * Persisted to localStorage at 'cb:currency' (profile-backed persistence comes later).
 */

export const DISPLAY_CURRENCIES = ['USD', 'VND', 'EUR'] as const
export type DisplayCurrency = (typeof DISPLAY_CURRENCIES)[number]

export const CURRENCY_STORAGE_KEY = 'cb:currency'
export const DEFAULT_CURRENCY: DisplayCurrency = 'USD'

/** Native symbol shown in the switcher next to the ISO code. */
export const CURRENCY_SYMBOLS: Record<DisplayCurrency, string> = {
  USD: '$',
  VND: '₫',
  EUR: '€',
}

/**
 * Reference rates (units of currency per 1 USD) for display-layer conversion.
 *
 * `FX_RATES` is the bundled snapshot (USDT/VND P2P market and EUR/USD interbank rate,
 * research dated 2026-11 — see docs/plan/competitor-brief.md §6) that seeds the in-memory
 * rates. Live rates from GET /api/market/fx replace it via `setFxRates` (hydrated once in
 * the root layout); if that fetch fails the snapshot keeps serving conversions. Not live
 * quotes — never present converted values as live prices.
 */
export const FX_RATES: Readonly<Record<DisplayCurrency, number>> = {
  USD: 1,
  VND: 26_300,
  EUR: 0.86,
}

export const FX_RATES_AS_OF = '2026-11'

let liveRates: Readonly<Record<DisplayCurrency, number>> = FX_RATES
let liveRatesAsOf: string = FX_RATES_AS_OF

/**
 * Replaces the snapshot rates in memory with live ones from GET /api/market/fx. Only sane
 * values for the supported display currencies are applied (USD stays pinned at 1), and
 * `fxVersion` is bumped so every `useFormat()` consumer re-renders with the new rates.
 */
export function setFxRates(rates: Readonly<Record<string, number>>, asOf: string): void {
  const next: Record<DisplayCurrency, number> = { ...liveRates }
  for (const code of DISPLAY_CURRENCIES) {
    if (code === 'USD') continue
    const rate = rates[code]
    if (typeof rate === 'number' && Number.isFinite(rate) && rate > 0) next[code] = rate
  }
  liveRates = next
  liveRatesAsOf = asOf
  useCurrencyStore.setState((s) => ({ fxVersion: s.fxVersion + 1 }))
}

/** The conversion rates currently in effect (live once hydrated, the snapshot otherwise). */
export function currentFxRates(): Readonly<Record<DisplayCurrency, number>> {
  return liveRates
}

/** When the current rates were taken (ISO date-time for live rates, the snapshot label otherwise). */
export function currentFxRatesAsOf(): string {
  return liveRatesAsOf
}

function isDisplayCurrency(value: string | null): value is DisplayCurrency {
  return value !== null && (DISPLAY_CURRENCIES as readonly string[]).includes(value)
}

export { isDisplayCurrency }

function readStoredCurrency(): DisplayCurrency {
  try {
    const stored = localStorage.getItem(CURRENCY_STORAGE_KEY)
    return isDisplayCurrency(stored) ? stored : DEFAULT_CURRENCY
  } catch {
    return DEFAULT_CURRENCY
  }
}

type CurrencyState = {
  currency: DisplayCurrency
  /** Bumped whenever live FX rates replace the snapshot, so `useFormat()` output refreshes. */
  fxVersion: number
  setCurrency: (currency: DisplayCurrency) => void
}

/** Display-currency preference only (never auth data) is persisted to localStorage. */
export const useCurrencyStore = create<CurrencyState>((set) => ({
  currency: readStoredCurrency(),
  fxVersion: 0,
  setCurrency: (currency) => {
    try {
      localStorage.setItem(CURRENCY_STORAGE_KEY, currency)
    } catch {
      // storage unavailable (private mode) — the choice still applies for this session
    }
    set({ currency })
  },
}))

/** The active display currency (USD default, VND + EUR supported). */
export function useDisplayCurrency(): DisplayCurrency {
  return useCurrencyStore((s) => s.currency)
}

/** Converts a USD amount into the target display currency using the rates in effect. */
export function convertFromUsd(
  valueUsd: number,
  currency: DisplayCurrency,
  rates: Readonly<Record<DisplayCurrency, number>> = liveRates,
): number {
  return valueUsd * rates[currency]
}
