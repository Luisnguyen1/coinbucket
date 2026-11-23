import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import { accountKeys, profileApi } from '../api/account-api'

export function useUserProfile() {
  return useQuery({ queryKey: accountKeys.profile(), queryFn: () => profileApi.get() })
}

export function useUpdateUserProfile() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: profileApi.update,
    onSuccess: (profile) => queryClient.setQueryData(accountKeys.profile(), profile),
  })
}
