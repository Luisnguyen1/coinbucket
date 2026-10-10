import { keepPreviousData, useQuery } from '@tanstack/react-query'

import type { CandleInterval } from '@/lib/api/types'

import { marketQueries, type CoinListParams } from '../api/market-api'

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
