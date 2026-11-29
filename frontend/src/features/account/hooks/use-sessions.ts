import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import { accountKeys, securityApi } from '../api/account-api'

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
    },
  })
}
