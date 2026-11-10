import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import type {
  ForgotPasswordRequest,
  LoginRequest,
  RegisterRequest,
  ResetPasswordRequest,
  VerifyEmailRequest,
} from '@/lib/api/types'

import { authApi } from '../api/auth-api'
import { tryRefresh, useAuthStore } from '../store'

export function useAuth() {
  const status = useAuthStore((s) => s.status)
  const user = useAuthStore((s) => s.user)
  return { status, user, isAuthenticated: status === 'authenticated' }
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
  return useMutation({
    mutationFn: (body: LoginRequest) => authApi.login(body),
    onSuccess: setSession,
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
    mutationFn: () => authApi.resendVerification(),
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
    },
  })
}
