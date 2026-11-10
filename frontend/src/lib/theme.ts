import { create } from 'zustand'

/** What the user picked. `system` follows the operating-system setting. */
export type Theme = 'system' | 'light' | 'dark'

/** What is actually painted. */
export type ResolvedTheme = 'light' | 'dark'

const STORAGE_KEY = 'cb-theme'
const DARK_QUERY = '(prefers-color-scheme: dark)'

function darkMedia(): MediaQueryList | null {
  if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return null
  return window.matchMedia(DARK_QUERY)
}

export function resolveTheme(theme: Theme): ResolvedTheme {
  if (theme !== 'system') return theme
  return darkMedia()?.matches ? 'dark' : 'light'
}

function readStoredTheme(): Theme {
  try {
    const stored = localStorage.getItem(STORAGE_KEY)
    return stored === 'light' || stored === 'dark' || stored === 'system' ? stored : 'system'
  } catch {
    return 'system'
  }
}

function applyTheme(theme: Theme) {
  const resolved = resolveTheme(theme)
  document.documentElement.classList.toggle('dark', resolved === 'dark')
  document.documentElement.style.colorScheme = resolved
  return resolved
}

type ThemeState = {
  theme: Theme
  resolvedTheme: ResolvedTheme
  setTheme: (theme: Theme) => void
  toggle: () => void
}

/** Theme preference only (never auth data) is persisted to localStorage for guests. */
export const useThemeStore = create<ThemeState>((set, get) => {
  const initial = readStoredTheme()
  const resolved = applyTheme(initial)

  return {
    theme: initial,
    resolvedTheme: resolved,
    setTheme: (theme) => {
      const next = applyTheme(theme)
      try {
        localStorage.setItem(STORAGE_KEY, theme)
      } catch {
        // storage unavailable (private mode) — theme still applies for this session
      }
      set({ theme, resolvedTheme: next })
    },
    toggle: () => get().setTheme(get().resolvedTheme === 'dark' ? 'light' : 'dark'),
  }
})

// `system` must follow the OS live, not only at startup.
darkMedia()?.addEventListener('change', () => {
  if (useThemeStore.getState().theme !== 'system') return
  const resolved = applyTheme('system')
  useThemeStore.setState({ resolvedTheme: resolved })
})
