import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import { useDebouncedValue } from '@/lib/use-debounced-value'

import { convertApi } from '../api/convert-api'

/** Query keys for the convert feature (trading module namespace). */
export const convertKeys = {
  all: ['trading', 'convert'] as const,
  quote: (fromAsset: string, toAsset: string, fromAmount: string) =>
    [...convertKeys.all, 'quote', fromAsset, toAsset, fromAmount] as const,
}

/**
 * Live quote for the current form inputs. Debounces 500ms, keeps the previous
 * quote visible while the next one loads, and never auto-refetches an old quote
 * (each quote is single-use, ~15s; expiry is handled in the UI with a re-quote).
 */
export function useConvertQuote(input: {
  fromAsset: string
  toAsset: string
  amount: string
  enabled: boolean
}) {
  const debouncedAmount = useDebouncedValue(input.amount, 500)
  return useQuery({
    queryKey: convertKeys.quote(input.fromAsset, input.toAsset, debouncedAmount),
    queryFn: () =>
      convertApi.quote({
        fromAsset: input.fromAsset,
        toAsset: input.toAsset,
        fromAmount: debouncedAmount,
      }),
    enabled: input.enabled && debouncedAmount !== '',
    placeholderData: (previous) => previous,
    staleTime: Infinity,
    retry: false,
  })
}

/** Executes a live quote; invalidates trading balances so the new asset shows up. */
export function useExecuteConvert() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ quoteId }: { quoteId: string }) => {
      // Fresh key per user gesture — a deliberate second click is a new conversion.
      const idempotencyKey = crypto.randomUUID()
      return convertApi.execute(quoteId, idempotencyKey)
    },
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['trading', 'assets'] })
      void queryClient.invalidateQueries({ queryKey: convertKeys.all })
    },
  })
}

/** i18n keys for mapped convert error codes (typed for the t() call sites). */
export type ConvertErrorI18nKey =
  | 'convert.errors.ConvertRouteNotFound'
  | 'convert.errors.ConvertQuoteExpired'
  | 'convert.errors.ConvertSlippageExceeded'
  | 'convert.errors.ConvertBelowMinimum'
  | 'convert.errors.InsufficientFunds'

/** Maps convert API error codes to i18n keys; undefined when no mapping exists. */
export function convertErrorKey(code: string | undefined): ConvertErrorI18nKey | undefined {
  if (!code) return undefined
  switch (code) {
    case 'Trading.ConvertRouteNotFound':
      return 'convert.errors.ConvertRouteNotFound'
    case 'Trading.ConvertQuoteExpired':
      return 'convert.errors.ConvertQuoteExpired'
    case 'Trading.ConvertSlippageExceeded':
      return 'convert.errors.ConvertSlippageExceeded'
    case 'Trading.ConvertBelowMinimum':
      return 'convert.errors.ConvertBelowMinimum'
    case 'Ledger.InsufficientFunds':
      return 'convert.errors.InsufficientFunds'
    default:
      return undefined
  }
}
