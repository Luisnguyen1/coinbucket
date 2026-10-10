import { create } from 'zustand'

import { setAuthHandlers } from '@/lib/api/client'
import type { AuthResponse, User } from '@/lib/api/types'

import { refreshSession } from './api/auth-api'

type AuthStatus = 'initializing' | 'authenticated' | 'anonymous'

type AuthState = {
  status: AuthStatus
  /** Short-lived JWT, kept in memory only. The refresh token lives in an httpOnly cookie. */
  accessToken: string | null
  user: User | null
  setSession: (session: AuthResponse) => void
  clearSession: () => void
}

export const useAuthStore = create<AuthState>((set) => ({
  status: 'initializing',
  accessToken: null,
  user: null,
  setSession: (session) =>
    set({ status: 'authenticated', accessToken: session.accessToken, user: session.user }),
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
