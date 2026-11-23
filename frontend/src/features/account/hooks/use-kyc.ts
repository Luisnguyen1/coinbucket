import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import { accountKeys, kycApi } from '../api/account-api'

export function useKycProfile() {
  return useQuery({ queryKey: accountKeys.kyc(), queryFn: () => kycApi.profile() })
}

export function useSubmitKyc() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (tier: number) => kycApi.submit(tier),
    onSuccess: (profile) => queryClient.setQueryData(accountKeys.kyc(), profile),
  })
}
