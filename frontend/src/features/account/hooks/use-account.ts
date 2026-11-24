import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import type { AuthResponse, ChangePasswordRequest } from '@/lib/api/types'

import { useAuthStore } from '@/features/auth/store'

import { accountApi } from '../api/account-api'

export const externalLoginsQueryKey = ['account', 'external-logins'] as const

export function useExternalLogins() {
  const status = useAuthStore((s) => s.status)
  return useQuery({
    queryKey: externalLoginsQueryKey,
    queryFn: accountApi.externalLogins,
    enabled: status === 'authenticated',
  })
}

/** Mints the one-time ticket the browser redirect needs to link Google. */
export function useCreateExternalLinkTicket() {
  return useMutation({ mutationFn: () => accountApi.createLinkTicket() })
}

export function useRemoveExternalLogin() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => accountApi.removeExternalLogin(),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: externalLoginsQueryKey }),
  })
}

export function useChangePassword() {
  const setSession = useAuthStore((s) => s.setSession)
  return useMutation<AuthResponse, Error, ChangePasswordRequest>({
    mutationFn: (body) => accountApi.changePassword(body),
    onSuccess: (session) => setSession(session),
  })
}
