import { keepPreviousData, useQueries, useQuery } from '@tanstack/react-query'
import { useMemo } from 'react'

import type { CandleInterval } from '@/lib/api/types'

import { marketQueries, type CoinListParams } from '../api/market-api'

const SPARKLINE_BATCH_SIZE = 10

export function useCoins(params: CoinListParams) {
  return useQuery({ ...marketQueries.coinList(params), placeholderData: keepPreviousData })
}

export function useCoin(slug: string) {
  return useQuery(marketQueries.coin(slug))
}

export function useCandles(slug: string, interval: CandleInterval) {
  return useQuery({ ...marketQueries.candles(slug, interval), placeholderData: keepPreviousData })
}

export function useGlobalStats() {
  return useQuery(marketQueries.global())
}

export function useHighlights(currency?: string) {
  return useQuery(marketQueries.highlights(currency))
}

export function useCategories(currency?: string) {
  return useQuery(marketQueries.categories(currency))
}

/** 7-day sparkline series (slug → close prices) for the given page of coins, batched at 10 slugs per request. */
export function useSparklines(slugs: string[]) {
  const chunks = useMemo(() => {
    const out: string[] = []
    for (let i = 0; i < slugs.length; i += SPARKLINE_BATCH_SIZE) {
      out.push(slugs.slice(i, i + SPARKLINE_BATCH_SIZE).join(','))
    }
    return out
  }, [slugs])

  const results = useQueries({
    queries: chunks.map((csv) => ({
      ...marketQueries.sparklines(csv),
      enabled: csv.length > 0,
      placeholderData: keepPreviousData,
    })),
  })

  const data = useMemo(() => {
    const merged: Record<string, number[]> = {}
    for (const res of results) {
      if (res.data) {
        Object.assign(merged, res.data)
      }
    }
    return merged
  }, [results])

  return {
    data,
    isLoading: results.some((r) => r.isLoading),
  }
}
