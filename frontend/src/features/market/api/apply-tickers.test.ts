import { QueryClient } from '@tanstack/react-query'
import { describe, expect, it } from 'vitest'

import type { CoinSummary, PagedResult, Ticker } from '@/lib/api/types'

import { applyTickers } from './apply-tickers'
import { marketKeys } from './market-api'

const btc: CoinSummary = {
  id: '1',
  slug: 'bitcoin',
  symbol: 'btc',
  name: 'Bitcoin',
  imageUrl: null,
  rank: 1,
  priceUsd: 60000,
  change24hPct: 1,
  marketCapUsd: 1,
  volume24hUsd: 1,
  circulatingSupply: 1,
  lastUpdatedAt: '2026-10-10T00:00:00Z',
}

const ticker: Ticker = {
  slug: 'bitcoin',
  symbol: 'btc',
  priceUsd: 61000,
  change24hPct: 2.5,
  volume24hUsd: 2,
  marketCapUsd: 3,
  timestamp: '2026-10-10T00:01:00Z',
}

describe('applyTickers', () => {
  it('updates coin lists, the watchlist and coin detail caches', () => {
    const qc = new QueryClient()
    const listKey = marketKeys.coinList({ page: 1, pageSize: 50, sort: 'rank' })
    qc.setQueryData<PagedResult<CoinSummary>>(listKey, {
      items: [btc],
      page: 1,
      pageSize: 50,
      totalCount: 1,
    })
    qc.setQueryData<CoinSummary[]>(marketKeys.watchlist(), [btc])
    qc.setQueryData(marketKeys.coin('bitcoin'), { ...btc, high24hUsd: 1 })

    applyTickers(qc, [ticker])

    expect(qc.getQueryData<PagedResult<CoinSummary>>(listKey)?.items[0]?.priceUsd).toBe(61000)
    expect(qc.getQueryData<CoinSummary[]>(marketKeys.watchlist())?.[0]?.change24hPct).toBe(2.5)
    expect(qc.getQueryData<CoinSummary>(marketKeys.coin('bitcoin'))).toMatchObject({
      priceUsd: 61000,
      high24hUsd: 1,
      lastUpdatedAt: ticker.timestamp,
    })
  })

  it('does not create cache entries for coins that are not loaded', () => {
    const qc = new QueryClient()
    applyTickers(qc, [ticker])
    expect(qc.getQueryData(marketKeys.coin('bitcoin'))).toBeUndefined()
    expect(qc.getQueryData(marketKeys.watchlist())).toBeUndefined()
  })
})
