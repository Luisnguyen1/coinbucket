import { useMutation, useQueryClient } from '@tanstack/react-query'

import type { LoginRequest, RegisterRequest, TwoFactorLoginRequest } from '@/lib/api/types'
import { isTwoFactorChallenge } from '@/lib/api/types'

import { authApi } from '../api/auth-api'
import { useAuthStore } from '../store'

export function useAuth() {
  const status = useAuthStore((s) => s.status)
  const user = useAuthStore((s) => s.user)
  return { status, user, isAuthenticated: status === 'authenticated' }
}

export function useLogin() {
  const setSession = useAuthStore((s) => s.setSession)
  return useMutation({
    mutationFn: (body: LoginRequest) => authApi.login(body),
    onSuccess: (result) => {
      // A 2FA challenge carries a ticket instead of a session; the login form collects the code.
      if (!isTwoFactorChallenge(result)) {
        setSession(result)
      }
    },
  })
}

/** Step 2 of sign-in for accounts with 2FA: exchange the ticket + TOTP/recovery code for a session. */
export function useLoginTwoFactor() {
  const setSession = useAuthStore((s) => s.setSession)
  return useMutation({
    mutationFn: (body: TwoFactorLoginRequest) => authApi.loginTwoFactor(body),
    onSuccess: setSession,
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
