import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import { accountKeys, passkeysApi } from '../api/account-api'

export function usePasskeys() {
  return useQuery({
    queryKey: accountKeys.passkeys(),
    queryFn: () => passkeysApi.list(),
  })
}

export function useCreatePasskey() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: async (label: string) => {
      const options = await passkeysApi.createOptions(label)
      const { registerPasskey } = await import('@/features/auth/lib/webauthn')
      const attestation = await registerPasskey(options)
      if (!attestation) return null
      return passkeysApi.verify(attestation)
    },
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: accountKeys.passkeys() })
    },
  })
}

export function useDeletePasskey() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => passkeysApi.remove(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: accountKeys.passkeys() })
    },
  })
}