import { create } from 'zustand'

export type Theme = 'dark' | 'light'

const STORAGE_KEY = 'cb-theme'

function readStoredTheme(): Theme {
  try {
    return localStorage.getItem(STORAGE_KEY) === 'light' ? 'light' : 'dark'
  } catch {
    return 'dark'
  }
}

function applyTheme(theme: Theme) {
  document.documentElement.classList.toggle('dark', theme === 'dark')
  document.documentElement.style.colorScheme = theme
}

type ThemeState = {
  theme: Theme
  toggle: () => void
}

/** Theme preference only (never auth data) is persisted to localStorage. */
export const useThemeStore = create<ThemeState>((set, get) => {
  const initial = readStoredTheme()
  applyTheme(initial)
  return {
    theme: initial,
    toggle: () => {
      const next: Theme = get().theme === 'dark' ? 'light' : 'dark'
      applyTheme(next)
      try {
        localStorage.setItem(STORAGE_KEY, next)
      } catch {
        // storage unavailable (private mode) — theme still applies for this session
      }
      set({ theme: next })
    },
  }
})
