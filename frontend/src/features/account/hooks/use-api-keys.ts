import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import type { ApiKeyCreateRequest, ApiKeyUpdateRequest } from '@/lib/api/types'

import { accountKeys, apiKeysApi } from '../api/account-api'

export function useApiKeys() {
  return useQuery({ queryKey: accountKeys.apiKeys(), queryFn: () => apiKeysApi.list() })
}

export function useCreateApiKey() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: ApiKeyCreateRequest) => apiKeysApi.create(body),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: accountKeys.apiKeys() }),
  })
}

export function useUpdateApiKey() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, body }: { id: string; body: ApiKeyUpdateRequest }) => apiKeysApi.update(id, body),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: accountKeys.apiKeys() }),
  })
}

export function useRevokeApiKey() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => apiKeysApi.revoke(id),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: accountKeys.apiKeys() }),
  })
}
