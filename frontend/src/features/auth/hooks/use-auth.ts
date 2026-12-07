import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import { mergeGuestWatchlist } from '@/features/market/hooks/use-watchlist'
import type {
  ForgotPasswordRequest,
  LoginRequest,
  RegisterRequest,
  ResetPasswordRequest,
  TwoFactorLoginRequest,
  VerifyEmailRequest,
} from '@/lib/api/types'
import { isTwoFactorChallenge } from '@/lib/api/types'

import { authApi } from '../api/auth-api'
import { tryRefresh, useAuthStore } from '../store'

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

/** Which provider buttons to show; the configuration only changes on deploy, so cache it forever. */
export function useAuthProviders() {
  return useQuery({
    queryKey: ['auth', 'providers'],
    queryFn: authApi.providers,
    staleTime: Infinity,
    gcTime: Infinity,
  })
}

export function useGoogleEnabled(): boolean {
  const { data } = useAuthProviders()
  return data?.includes('google') ?? false
}

export function useLogin() {
  const setSession = useAuthStore((s) => s.setSession)
  const mergeGuestWatchlistOnSession = useMergeGuestWatchlistOnSession()
  return useMutation({
    mutationFn: (body: LoginRequest) => authApi.login(body),
    onSuccess: (result) => {
      // A 2FA challenge carries no tokens and must never create a session. Only a completed
      // step 1 (requiresTwoFactor === false) may sign the user in.
      if (result.requiresTwoFactor === false && result.accessToken) {
        setSession(
          {
            accessToken: result.accessToken,
            expiresAt: result.expiresAt ?? '',
            user: result.user!,
          },
          false,
        )
        mergeGuestWatchlistOnSession()
      } else if (isTwoFactorChallenge(result)) {
        useAuthStore.getState().setTwoFactorEnabled(true)
      }
    },
  })
}

/** Step 2 of sign-in: redeem the challenge with a TOTP or recovery code for a full session. */
export function useCompleteTwoFactorLogin() {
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

export function useVerifyEmail() {
  return useMutation({
    mutationFn: (body: VerifyEmailRequest) => authApi.verifyEmail(body),
    onSuccess: async () => {
      // Pick up the new email_verified claim and emailVerified flag for the current session.
      if (useAuthStore.getState().status !== 'anonymous') await tryRefresh()
    },
  })
}

export function useResendVerification() {
  return useMutation({
    mutationFn: (email?: string) => {
      const resolved = email ?? useAuthStore.getState().user?.email
      if (!resolved) throw new Error('No email address available.')
      return authApi.resendVerification(resolved)
    },
  })
}

export function useForgotPassword() {
  return useMutation({
    mutationFn: (body: ForgotPasswordRequest) => authApi.forgotPassword(body),
  })
}

export function useResetPassword() {
  return useMutation({
    mutationFn: (body: ResetPasswordRequest) => authApi.resetPassword(body),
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
      queryClient.removeQueries({ queryKey: ['kyc'] })
    },
  })
}
