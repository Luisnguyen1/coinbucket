import { beforeEach, describe, expect, it, vi } from 'vitest'

import { DEFAULT_PREFERENCES, applyPreferences, usePreferencesStore } from './preferences-store'

describe('preferences store', () => {
  beforeEach(() => {
    localStorage.clear()
    usePreferencesStore.setState({ ...DEFAULT_PREFERENCES })
  })

  it('starts with the backend defaults', () => {
    expect(usePreferencesStore.getState().currency).toBe('USD')
    expect(usePreferencesStore.getState().timeZone).toBe('UTC')
  })

  it('applies server preferences and remembers them for the next visit', () => {
    applyPreferences({ currency: 'VND', timeZone: 'Asia/Ho_Chi_Minh' })

    expect(usePreferencesStore.getState().currency).toBe('VND')
    expect(usePreferencesStore.getState().timeZone).toBe('Asia/Ho_Chi_Minh')
    expect(JSON.parse(localStorage.getItem('cb-preferences')!)).toEqual({
      currency: 'VND',
      timeZone: 'Asia/Ho_Chi_Minh',
    })
  })

  it('falls back to USD for a currency the app cannot render', () => {
    applyPreferences({ currency: 'GBP', timeZone: 'Europe/London' })

    expect(usePreferencesStore.getState().currency).toBe('USD')
    expect(usePreferencesStore.getState().timeZone).toBe('Europe/London')
  })

  it('reads a stored preference set', async () => {
    localStorage.setItem(
      'cb-preferences',
      JSON.stringify({ currency: 'EUR', timeZone: 'Europe/Berlin' }),
    )
    vi.resetModules()

    const module = await import('./preferences-store')

    expect(module.usePreferencesStore.getState().currency).toBe('EUR')
    expect(module.usePreferencesStore.getState().timeZone).toBe('Europe/Berlin')
  })
})
