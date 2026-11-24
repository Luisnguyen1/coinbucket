import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import { useSetTwoFactorEnabled } from '@/features/auth/hooks/use-auth'

import { accountKeys, securityApi, twoFactorApi } from '../api/account-api'

export const LOGIN_HISTORY_PAGE_SIZE = 10

// ─── Two-factor ────────────────────────────────────────────────────────────────

/** Step 1 of enabling 2FA: password check → QR + otpauth URI (server stores an unconfirmed secret). */
export function useTwoFactorSetup() {
  return useMutation({ mutationFn: (password: string) => twoFactorApi.setup(password) })
}

/** Step 2: verify the TOTP code → 2FA on + recovery codes (shown once). */
export function useTwoFactorEnable() {
  const setFlag = useSetTwoFactorEnabled()
  return useMutation({
    mutationFn: ({ code }: { password?: string; code: string }) =>
      twoFactorApi.enable(code),
    onSuccess: () => setFlag(true),
  })
}

/** Turn 2FA off (password + current TOTP/recovery code). */
export function useTwoFactorDisable() {
  const setFlag = useSetTwoFactorEnabled()
  return useMutation({
    mutationFn: ({ password, code }: { password: string; code: string }) =>
      twoFactorApi.disable(password, code),
    onSuccess: () => setFlag(false),
  })
}

export function useRegenerateRecoveryCodes() {
  return useMutation({
    mutationFn: ({ password, code }: { password: string; code: string }) =>
      twoFactorApi.regenerateRecoveryCodes(password, code),
  })
}

// ─── Sessions ──────────────────────────────────────────────────────────────────

export function useSessions() {
  return useQuery({ queryKey: accountKeys.sessions(), queryFn: () => securityApi.sessions() })
}

export function useRevokeSession() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => securityApi.revokeSession(id),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: accountKeys.sessions() }),
  })
}

export function useRevokeAllSessions() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => securityApi.revokeAllSessions(),
    onSuccess: () => {
      queryClient.removeQueries({ queryKey: accountKeys.all })
      // Revoking every session kills this one's refresh cookie too — drop local auth state.
    },
  })
}

// ─── Login history ─────────────────────────────────────────────────────────────

export function useLoginHistory(page: number) {
  return useQuery({
    queryKey: accountKeys.loginHistory(page, LOGIN_HISTORY_PAGE_SIZE),
    queryFn: () => securityApi.loginHistory(page, LOGIN_HISTORY_PAGE_SIZE),
    placeholderData: keepPreviousData,
  })
}

// ─── Anti-phishing code ────────────────────────────────────────────────────────

export function useSetAntiPhishingCode() {
  return useMutation({
    mutationFn: ({ code, password }: { code: string; password: string }) =>
      securityApi.setAntiPhishingCode(code, password),
  })
}
