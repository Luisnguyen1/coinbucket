import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import { alertKeys, alertQueries, alertsApi } from '../api/alerts-api'
import type { CreatePriceAlertRequest, PriceAlertStatusFilter } from '../api/types'

/** The caller's alerts, optionally filtered by status. */
export function usePriceAlerts(status: PriceAlertStatusFilter = undefined, enabled = true) {
  return useQuery({ ...alertQueries.list(status), enabled })
}

/** Creates an alert; invalidates every status filter of the list. */
export function useCreatePriceAlert(onCreated: () => void) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: CreatePriceAlertRequest) => alertsApi.create(body),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: alertKeys.all })
      onCreated()
    },
  })
}

/** Cancels (deletes) an alert; optimistic removal with rollback on failure. */
export function useDeletePriceAlert() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => alertsApi.remove(id),
    onMutate: async (id) => {
      await queryClient.cancelQueries({ queryKey: alertKeys.all })
      const lists = queryClient.getQueriesData<{ id: string }[]>({ queryKey: alertKeys.all })
      const previous = lists.map(([key, data]) => [key, data] as const)
      for (const [key] of lists) {
        queryClient.setQueryData(key, (current: { id: string }[] | undefined) =>
          current?.filter((a) => a.id !== id),
        )
      }
      return { previous }
    },
    onError: (_error, _id, context) => {
      context?.previous.forEach(([key, data]) => queryClient.setQueryData(key, data))
    },
    onSettled: () => void queryClient.invalidateQueries({ queryKey: alertKeys.all }),
  })
}

/** i18n keys for mapped alert API error codes (typed for the t() call sites). */
export type AlertErrorI18nKey = 'alerts.errors.AlertLimitReached' | 'alerts.errors.CoinNotFound'

/** Maps alert API error codes to i18n keys; undefined when no mapping exists. */
export function alertErrorKey(code: string | undefined): AlertErrorI18nKey | undefined {
  if (!code) return undefined
  if (code === 'Market.AlertLimitReached') return 'alerts.errors.AlertLimitReached'
  if (code === 'Market.CoinNotFound') return 'alerts.errors.CoinNotFound'
  return undefined
}
