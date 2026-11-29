import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import { accountKeys, securityApi } from '../api/account-api'

export const LOGIN_HISTORY_PAGE_SIZE = 20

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
    mutationFn: (includeCurrent: boolean) => securityApi.revokeAllSessions(includeCurrent),
    onSuccess: () => {
      queryClient.removeQueries({ queryKey: accountKeys.all })
      // Revoking every session kills this one's refresh cookie too — drop local auth state.
    },
  })
}

// ─── Login history ─────────────────────────────────────────────────────────────

export function useLoginHistory(page: number, pageSize = LOGIN_HISTORY_PAGE_SIZE) {
  return useQuery({
    queryKey: accountKeys.loginHistory(page, pageSize),
    queryFn: () => securityApi.loginHistory(page, pageSize),
    placeholderData: keepPreviousData,
  })
}

export function useReportUnrecognizedLogin() {
  return useMutation({
    mutationFn: (token: string) => securityApi.reportUnrecognizedLogin(token),
  })
}

// ─── Anti-phishing code ────────────────────────────────────────────────────────

export function useSetAntiPhishingCode() {
  return useMutation({
    mutationFn: ({ code, password }: { code: string; password: string }) =>
      securityApi.setAntiPhishingCode(code, password),
  })
}
