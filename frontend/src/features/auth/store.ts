import { create } from 'zustand'

import { applyPreferences } from '@/features/account/preferences-store'
import { setAuthHandlers } from '@/lib/api/client'
import type { AuthResponse, User, UserPreferences } from '@/lib/api/types'
import { useThemeStore, type Theme } from '@/lib/theme'

import { refreshSession } from './api/auth-api'

type AuthStatus = 'initializing' | 'authenticated' | 'anonymous'

type AuthState = {
  status: AuthStatus
  /** Short-lived JWT, kept in memory only. The refresh token lives in an httpOnly cookie. */
  accessToken: string | null
  user: User | null
  setSession: (session: AuthResponse) => void
  /** Replaces the cached user after a profile update, keeping the current token. */
  updateUser: (user: User) => void
  clearSession: () => void
}

function applyUserPreferences(preferences: UserPreferences) {
  applyPreferences({ currency: preferences.currency, timeZone: preferences.timeZone })
  const theme = preferences.theme
  if (theme === 'system' || theme === 'light' || theme === 'dark') {
    useThemeStore.getState().setTheme(theme as Theme)
  }
}

export const useAuthStore = create<AuthState>((set) => ({
  status: 'initializing',
  accessToken: null,
  user: null,
  setSession: (session) => {
    // Preferences are server-owned: every device applies them as soon as a session exists.
    applyUserPreferences(session.user.preferences)
    set({ status: 'authenticated', accessToken: session.accessToken, user: session.user })
  },
  updateUser: (user) => set({ user }),
  clearSession: () => set({ status: 'anonymous', accessToken: null, user: null }),
}))

/** Refresh using the httpOnly cookie; updates the store either way. */
export async function tryRefresh(): Promise<string | null> {
  const session = await refreshSession()
  if (session) {
    useAuthStore.getState().setSession(session)
    return session.accessToken
  }
  useAuthStore.getState().clearSession()
  return null
}

setAuthHandlers({
  getAccessToken: () => useAuthStore.getState().accessToken,
  refresh: tryRefresh,
})

/** Called once at startup to silently restore a previous session. */
export function bootstrapAuth(): Promise<unknown> {
  return tryRefresh()
}
