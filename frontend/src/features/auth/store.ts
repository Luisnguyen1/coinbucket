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
  /**
   * Whether TOTP 2FA is enabled, learned from the login handshake (`twoFactorRequired`) and kept
   * up to date by the account 2FA flows. `null` = unknown (session restored via silent refresh,
   * where no endpoint exposes the flag); the security page treats that as "off" and self-corrects
   * from the server's 409 when the account is actually enabled.
   */
  twoFactorEnabled: boolean | null
  setSession: (session: AuthResponse, twoFactorEnabled?: boolean) => void
  setTwoFactorEnabled: (enabled: boolean) => void
  clearSession: () => void
}

export const useAuthStore = create<AuthState>((set) => ({
  status: 'initializing',
  accessToken: null,
  user: null,
  twoFactorEnabled: null,
  setSession: (session, twoFactorEnabled) =>
    set(
      twoFactorEnabled === undefined
        ? { status: 'authenticated', accessToken: session.accessToken, user: session.user }
        : {
            status: 'authenticated',
            accessToken: session.accessToken,
            user: session.user,
            twoFactorEnabled,
          },
    ),
  setTwoFactorEnabled: (enabled) => set({ twoFactorEnabled: enabled }),
  clearSession: () =>
    set({ status: 'anonymous', accessToken: null, user: null, twoFactorEnabled: null }),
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
