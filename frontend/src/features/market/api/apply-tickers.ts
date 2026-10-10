import type { QueryClient } from '@tanstack/react-query'

import type { CoinDetail, CoinSummary, PagedResult, Ticker } from '@/lib/api/types'

import { marketKeys } from './market-api'

/** Returns a copy of `coin` with live ticker fields applied (or the same object if no ticker). */
export function mergeTicker<T extends CoinSummary>(coin: T, ticker: Ticker | undefined): T {
  if (!ticker) return coin
  return {
    ...coin,
    priceUsd: ticker.priceUsd,
    change24hPct: ticker.change24hPct,
    volume24hUsd: ticker.volume24hUsd,
    marketCapUsd: ticker.marketCapUsd,
    lastUpdatedAt: ticker.timestamp,
  }
}

/** Pushes a batch of live tickers into every cached market query that shows those coins. */
export function applyTickers(queryClient: QueryClient, tickers: Ticker[]) {
  if (tickers.length === 0) return
  const bySlug = new Map(tickers.map((t) => [t.slug, t]))

  queryClient.setQueriesData<PagedResult<CoinSummary>>(
    { queryKey: marketKeys.coinLists() },
    (page) => page && { ...page, items: page.items.map((c) => mergeTicker(c, bySlug.get(c.slug))) },
  )

  queryClient.setQueryData<CoinSummary[]>(marketKeys.watchlist(), (list) =>
    list?.map((c) => mergeTicker(c, bySlug.get(c.slug))),
  )

  for (const ticker of tickers) {
    queryClient.setQueryData<CoinDetail>(
      marketKeys.coin(ticker.slug),
      (coin) => coin && mergeTicker(coin, ticker),
    )
  }
}
