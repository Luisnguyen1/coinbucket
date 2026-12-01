import { keepPreviousData, useQuery } from '@tanstack/react-query'

import { securityApi } from '../api/account-api'

export const LOGIN_HISTORY_PAGE_SIZE = 20

export function useLoginHistory(page: number) {
  return useQuery({
    queryKey: ['account', 'login-history', page] as const,
    queryFn: () => securityApi.loginHistory(page, LOGIN_HISTORY_PAGE_SIZE),
    placeholderData: keepPreviousData,
  })
}
