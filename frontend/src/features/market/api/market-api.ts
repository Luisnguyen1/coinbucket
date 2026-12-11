import { useEffect } from 'react'
import { queryOptions, useQuery } from '@tanstack/react-query'

import { api, unwrap } from '@/lib/api/client'
import { setFxRates } from '@/lib/currency'
import type { CandleInterval, CoinSort, FxSnapshot } from '@/lib/api/types'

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
  fx: () => [...marketKeys.all, 'fx'] as const,
  watchlist: () => [...marketKeys.all, 'watchlist'] as const,
  sparklines: (slugsCsv: string) => [...marketKeys.all, 'sparklines', slugsCsv] as const,
    feedStatus: () => [...marketKeys.all, 'feed-status'] as const,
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
  fx: () =>
    queryOptions({
      queryKey: marketKeys.fx(),
      // The generator cannot type the decimal rates dictionary; FxSnapshot narrows it.
      queryFn: (): Promise<FxSnapshot> => unwrap(api.GET('/api/market/fx')),
      staleTime: 10 * 60_000,
      refetchInterval: 15 * 60_000,
    }),
  
    feedStatus: () =>
    queryOptions({
      queryKey: marketKeys.feedStatus(),
      queryFn: () => unwrap(api.GET('/api/market/feed-status')),
      staleTime: 5 * 60_000,
    }),
  watchlist: () =>
    queryOptions({
      queryKey: marketKeys.watchlist(),
      queryFn: () => unwrap(api.GET('/api/market/watchlist')),
    }),
  /**
   * 7-day close-price series for a CSV batch of slugs, keyed by slug. The generator
   * cannot type the decimal price arrays, so `pricesUsd` is coerced defensively;
   * coins without a usable series are simply absent from the map.
   */
  sparklines: (slugsCsv: string) =>
    queryOptions({
      queryKey: marketKeys.sparklines(slugsCsv),
      queryFn: async (): Promise<Record<string, number[]>> => {
        const data = await unwrap(
          api.GET('/api/market/sparklines', {
            params: { query: { slugs: slugsCsv, days: 7 } },
          }),
        )
        const bySlug: Record<string, number[]> = {}
        for (const coin of data.coins) {
          const prices = (coin.pricesUsd as unknown[]).map(Number).filter(Number.isFinite)
          if (prices.length > 1) bySlug[coin.slug] = prices
        }
        return bySlug
      },
      staleTime: 5 * 60_000,
    }),
}

/**
 * Live FX rates for the display-currency layer. Mounts once (root layout) and hydrates
 * `setFxRates` whenever a snapshot arrives; on failure nothing happens and the bundled
 * snapshot in `@/lib/currency` keeps converting.
 */
export function useFxRates() {
  const query = useQuery(marketQueries.fx())

  useEffect(() => {
    const snapshot = query.data
    if (snapshot) setFxRates(snapshot.rates, snapshot.updatedAt)
  }, [query.data])

  return query
}

export const watchlistApi = {
  add: (slug: string) =>
    unwrap(api.PUT('/api/market/watchlist/{slug}', { params: { path: { slug } } })),
  remove: (slug: string) =>
    unwrap(api.DELETE('/api/market/watchlist/{slug}', { params: { path: { slug } } })),
}
