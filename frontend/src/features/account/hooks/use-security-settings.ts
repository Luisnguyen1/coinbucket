import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import { accountKeys, securityApi } from '../api/account-api'

export function useSecuritySummary() {
  return useQuery({
    queryKey: accountKeys.security(),
    queryFn: () => securityApi.securitySummary(),
  })
}

export function useSetAntiPhishingCodeV2() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: { code: string; password: string; twoFactorCode?: string }) =>
      securityApi.setAntiPhishingCode(body.code, body.password, body.twoFactorCode),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: accountKeys.security() }),
  })
}

export function useRemoveAntiPhishingCode() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: { password: string; twoFactorCode?: string }) =>
      securityApi.removeAntiPhishingCode(body.password, body.twoFactorCode),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: accountKeys.security() }),
  })
}
