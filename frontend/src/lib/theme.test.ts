import { beforeEach, describe, expect, it, vi } from 'vitest'

type MediaListener = (event: MediaQueryListEvent) => void

function stubMatchMedia(initialMatches: boolean) {
  const listeners = new Set<MediaListener>()
  const query = {
    matches: initialMatches,
    media: '(prefers-color-scheme: dark)',
    addEventListener: (_type: string, listener: MediaListener) => listeners.add(listener),
    removeEventListener: (_type: string, listener: MediaListener) => listeners.delete(listener),
  }

  vi.stubGlobal(
    'matchMedia',
    vi.fn(() => query),
  )

  return {
    setDark(dark: boolean) {
      query.matches = dark
      listeners.forEach((listener) => listener({ matches: dark } as MediaQueryListEvent))
    },
  }
}

async function loadTheme() {
  vi.resetModules()
  return import('./theme')
}

describe('theme store', () => {
  beforeEach(() => {
    localStorage.clear()
    document.documentElement.className = ''
    vi.unstubAllGlobals()
  })

  it('follows the operating system when the theme is system', async () => {
    const media = stubMatchMedia(true)
    const { useThemeStore } = await loadTheme()

    expect(useThemeStore.getState().resolvedTheme).toBe('dark')
    expect(document.documentElement.classList.contains('dark')).toBe(true)

    media.setDark(false)

    expect(useThemeStore.getState().resolvedTheme).toBe('light')
    expect(document.documentElement.classList.contains('dark')).toBe(false)
  })

  it('keeps an explicit theme when the system setting changes', async () => {
    const media = stubMatchMedia(false)
    const { useThemeStore } = await loadTheme()

    useThemeStore.getState().setTheme('dark')
    expect(document.documentElement.classList.contains('dark')).toBe(true)
    expect(localStorage.getItem('cb-theme')).toBe('dark')

    media.setDark(false)

    expect(useThemeStore.getState().resolvedTheme).toBe('dark')
    expect(document.documentElement.classList.contains('dark')).toBe(true)
  })

  it('restores the stored theme on load', async () => {
    localStorage.setItem('cb-theme', 'light')
    stubMatchMedia(true)
    const { useThemeStore } = await loadTheme()

    expect(useThemeStore.getState().theme).toBe('light')
    expect(useThemeStore.getState().resolvedTheme).toBe('light')
  })

  it('ignores an unknown stored value', async () => {
    localStorage.setItem('cb-theme', 'neon')
    stubMatchMedia(false)
    const { useThemeStore } = await loadTheme()

    expect(useThemeStore.getState().theme).toBe('system')
  })
})
