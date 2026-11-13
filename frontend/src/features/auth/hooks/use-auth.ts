import { useMutation, useQueryClient } from '@tanstack/react-query'

import { mergeGuestWatchlist } from '@/features/market/hooks/use-watchlist'
import type { LoginRequest, RegisterRequest, TwoFactorLoginRequest } from '@/lib/api/types'
import { isTwoFactorChallenge } from '@/lib/api/types'

import { authApi } from '../api/auth-api'
import { useAuthStore } from '../store'

/**
 * After any successful sign-in, fold the visitor's localStorage guest watchlist
 * into the account (WCH-002). Fire-and-forget: failures keep the local set and
 * retry at the next login.
 */
function useMergeGuestWatchlistOnSession() {
  const queryClient = useQueryClient()
  return () => void mergeGuestWatchlist(queryClient)
}

export function useAuth() {
  const status = useAuthStore((s) => s.status)
  const user = useAuthStore((s) => s.user)
  const twoFactorEnabled = useAuthStore((s) => s.twoFactorEnabled)
  return { status, user, isAuthenticated: status === 'authenticated', twoFactorEnabled }
}

/** Whether the account has TOTP 2FA enabled (learned at login; `null` after silent restore). */
export function useTwoFactorEnabled(): boolean | null {
  return useAuthStore((s) => s.twoFactorEnabled)
}

/** Records a 2FA enable/disable from the account security page. */
export function useSetTwoFactorEnabled() {
  return useAuthStore((s) => s.setTwoFactorEnabled)
}

/**
 * Live access-token getter for transports that must read it per request instead of per mount
 * (SignalR's `accessTokenFactory`): always resolves to the freshest in-memory token.
 */
export function getAccessToken(): string | null {
  return useAuthStore.getState().accessToken
}

export function useLogin() {
  const setSession = useAuthStore((s) => s.setSession)
  const mergeGuestWatchlistOnSession = useMergeGuestWatchlistOnSession()
  return useMutation({
    mutationFn: (body: LoginRequest) => authApi.login(body),
    onSuccess: (result) => {
      // A 2FA challenge carries a ticket instead of a session; the login form collects the code.
      // Either way the handshake tells us whether the account has 2FA enabled.
      if (!isTwoFactorChallenge(result)) {
        setSession(result, false)
        mergeGuestWatchlistOnSession()
      } else {
        useAuthStore.getState().setTwoFactorEnabled(true)
      }
    },
  })
}

/** Step 2 of sign-in for accounts with 2FA: exchange the ticket + TOTP/recovery code for a session. */
export function useLoginTwoFactor() {
  const setSession = useAuthStore((s) => s.setSession)
  const mergeGuestWatchlistOnSession = useMergeGuestWatchlistOnSession()
  return useMutation({
    mutationFn: (body: TwoFactorLoginRequest) => authApi.loginTwoFactor(body),
    onSuccess: (result) => {
      setSession(result, true)
      mergeGuestWatchlistOnSession()
    },
  })
}

export function useRegister() {
  return useMutation({
    mutationFn: (body: RegisterRequest) => authApi.register(body),
  })
}

export function useLogout() {
  const clearSession = useAuthStore((s) => s.clearSession)
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => authApi.logout(),
    onSettled: () => {
      clearSession()
      queryClient.removeQueries({ queryKey: ['market', 'watchlist'] })
    },
  })
}
