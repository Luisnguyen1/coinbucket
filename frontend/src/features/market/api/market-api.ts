import { queryOptions } from '@tanstack/react-query'

import { api, unwrap } from '@/lib/api/client'
import type { CandleInterval, CoinSort } from '@/lib/api/types'

export type CoinListParams = {
  page: number
  pageSize: number
  sort: CoinSort
  search?: string
}

/** Query key factory — every market query key starts with ['market']. */
export const marketKeys = {
  all: ['market'] as const,
  coinLists: () => [...marketKeys.all, 'coins'] as const,
  coinList: (params: CoinListParams) => [...marketKeys.coinLists(), params] as const,
  coin: (slug: string) => [...marketKeys.all, 'coin', slug] as const,
  candles: (slug: string, interval: CandleInterval) =>
    [...marketKeys.all, 'candles', slug, interval] as const,
  global: () => [...marketKeys.all, 'global'] as const,
  watchlist: () => [...marketKeys.all, 'watchlist'] as const,
}

export const marketQueries = {
  coinList: (params: CoinListParams) =>
    queryOptions({
      queryKey: marketKeys.coinList(params),
      queryFn: () =>
        unwrap(
          api.GET('/api/market/coins', {
            params: { query: { ...params, search: params.search || undefined } },
          }),
        ),
    }),
  coin: (slug: string) =>
    queryOptions({
      queryKey: marketKeys.coin(slug),
      queryFn: () => unwrap(api.GET('/api/market/coins/{slug}', { params: { path: { slug } } })),
    }),
  candles: (slug: string, interval: CandleInterval, limit = 200) =>
    queryOptions({
      queryKey: marketKeys.candles(slug, interval),
      queryFn: () =>
        unwrap(
          api.GET('/api/market/coins/{slug}/candles', {
            params: { path: { slug }, query: { interval, limit } },
          }),
        ),
      staleTime: 60_000,
    }),
  global: () =>
    queryOptions({
      queryKey: marketKeys.global(),
      queryFn: () => unwrap(api.GET('/api/market/global')),
      refetchInterval: 60_000,
    }),
  watchlist: () =>
    queryOptions({
      queryKey: marketKeys.watchlist(),
      queryFn: () => unwrap(api.GET('/api/market/watchlist')),
    }),
}

export const watchlistApi = {
  add: (slug: string) =>
    unwrap(api.PUT('/api/market/watchlist/{slug}', { params: { path: { slug } } })),
  remove: (slug: string) =>
    unwrap(api.DELETE('/api/market/watchlist/{slug}', { params: { path: { slug } } })),
}
