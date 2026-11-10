import { create } from 'zustand'

/** Currencies the product supports; mirrors UserPreferences.SupportedCurrencies in the backend. */
export const SUPPORTED_CURRENCIES = ['USD', 'VND', 'EUR'] as const

export type Currency = (typeof SUPPORTED_CURRENCIES)[number]

export type Preferences = {
  currency: Currency
  timeZone: string
}

const STORAGE_KEY = 'cb-preferences'
export const DEFAULT_PREFERENCES: Preferences = { currency: 'USD', timeZone: 'UTC' }

export function isSupportedCurrency(value: string): value is Currency {
  return (SUPPORTED_CURRENCIES as readonly string[]).includes(value)
}

function readStoredPreferences(): Preferences {
  try {
    const raw = localStorage.getItem(STORAGE_KEY)
    if (!raw) return DEFAULT_PREFERENCES
    const parsed = JSON.parse(raw) as Partial<Preferences>
    return {
      currency:
        typeof parsed.currency === 'string' && isSupportedCurrency(parsed.currency)
          ? parsed.currency
          : DEFAULT_PREFERENCES.currency,
      timeZone:
        typeof parsed.timeZone === 'string' && parsed.timeZone.length > 0
          ? parsed.timeZone
          : DEFAULT_PREFERENCES.timeZone,
    }
  } catch {
    return DEFAULT_PREFERENCES
  }
}

type PreferencesState = Preferences & {
  /** Applies server preferences after sign-in (or a successful update). */
  applyPreferences: (preferences: { currency: string; timeZone: string }) => void
}

export const usePreferencesStore = create<PreferencesState>((set) => ({
  ...readStoredPreferences(),
  applyPreferences: (preferences) => {
    const currency = isSupportedCurrency(preferences.currency)
      ? preferences.currency
      : DEFAULT_PREFERENCES.currency
    const timeZone = preferences.timeZone || DEFAULT_PREFERENCES.timeZone
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify({ currency, timeZone }))
    } catch {
      // storage unavailable (private mode) — preferences still apply for this session
    }
    set({ currency, timeZone })
  },
}))

/** Non-reactive read for formatters and event handlers. */
export function currentPreferences(): Preferences {
  const { currency, timeZone } = usePreferencesStore.getState()
  return { currency, timeZone }
}

export function applyPreferences(preferences: { currency: string; timeZone: string }) {
  usePreferencesStore.getState().applyPreferences(preferences)
}
