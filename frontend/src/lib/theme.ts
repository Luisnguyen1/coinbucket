import { create } from 'zustand'

export type Theme = 'dark' | 'light'
/** The user-facing preference: explicit dark/light or follow the OS (`system`). */
export type ThemePreference = Theme | 'system'

const STORAGE_KEY = 'cb-theme'

function isTheme(value: string | null): value is ThemePreference {
  return value === 'dark' || value === 'light' || value === 'system'
}

function readStoredPreference(): ThemePreference {
  try {
    const stored = localStorage.getItem(STORAGE_KEY)
    // No stored choice means "follow the OS", not a forced dark theme.
    return isTheme(stored) ? stored : 'system'
  } catch {
    return 'system'
  }
}

function systemPrefersDark(): boolean {
  return (
    typeof window !== 'undefined' &&
    typeof window.matchMedia === 'function' &&
    window.matchMedia('(prefers-color-scheme: dark)').matches
  )
}

function resolveTheme(preference: ThemePreference): Theme {
  return preference === 'system' ? (systemPrefersDark() ? 'dark' : 'light') : preference
}

function applyTheme(theme: Theme) {
  document.documentElement.classList.toggle('dark', theme === 'dark')
  // Token block selector (index.css); the class above drives `dark:` utilities.
  document.documentElement.dataset.theme = theme
  document.documentElement.style.colorScheme = theme
}

type ThemeState = {
  /** What the user picked (persisted). */
  preference: ThemePreference
  /** What is rendered — `system` resolved against the OS setting. */
  theme: Theme
  setPreference: (preference: ThemePreference) => void
  toggle: () => void
}

/** Theme preference only (never auth data) is persisted to localStorage. */
export const useThemeStore = create<ThemeState>((set, get) => {
  const initial = readStoredPreference()
  applyTheme(resolveTheme(initial))
  return {
    preference: initial,
    theme: resolveTheme(initial),
    setPreference: (preference) => {
      const theme = resolveTheme(preference)
      applyTheme(theme)
      try {
        localStorage.setItem(STORAGE_KEY, preference)
      } catch {
        // storage unavailable (private mode) — theme still applies for this session
      }
      set({ preference, theme })
    },
    // The header toggle stays a binary switch: it always lands on an explicit theme.
    toggle: () => {
      const next: Theme = get().theme === 'dark' ? 'light' : 'dark'
      get().setPreference(next)
    },
  }
})

// Follow the OS while the preference is `system` (no React involvement needed).
if (typeof window !== 'undefined' && window.matchMedia) {
  const media = window.matchMedia('(prefers-color-scheme: dark)')
  media.addEventListener('change', () => {
    const { preference, setPreference } = useThemeStore.getState()
    if (preference === 'system') setPreference('system') // re-resolve and re-apply
  })
}
