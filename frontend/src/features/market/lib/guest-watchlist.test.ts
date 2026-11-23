import { QueryClient } from '@tanstack/react-query'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import type * as MarketApi from '../api/market-api'
import type { CoinSummary } from '@/lib/api/types'

import { GUEST_WATCHLIST_KEY } from './guest-watchlist'

// The merge reads the server list and PUTs additions through market-api; stub
// both surfaces so no real HTTP happens.
const addMock = vi.fn<(slug: string) => Promise<unknown>>()
const serverListMock = vi.fn<() => Promise<CoinSummary[]>>()
vi.mock('../api/market-api', async (importOriginal) => {
  const actual = await importOriginal<typeof MarketApi>()
  return {
    ...actual,
    watchlistApi: {
      ...actual.watchlistApi,
      add: (slug: string) => addMock(slug),
    },
    marketQueries: {
      ...actual.marketQueries,
      watchlist: () => ({
        queryKey: ['market', 'watchlist'],
        queryFn: () => serverListMock(),
      }),
    },
  }
})

// sonner toasts render outside jsdom; silence them.
vi.mock('sonner', () => ({ toast: { success: vi.fn(), error: vi.fn() } }))

const coin = (slug: string): CoinSummary => ({
  id: `id-${slug}`,
  slug,
  symbol: slug.toUpperCase(),
  name: `Coin ${slug}`,
  imageUrl: null,
  rank: 1,
  price: 100,
  change24hPct: 1,
  marketCap: 1000,
  volume24h: 10,
  circulatingSupply: null,
  lastUpdatedAt: '2026-11-12T00:00:00Z',
  currency: 'USD',
})

const stored = (slugs: string[]) => JSON.stringify(slugs.map((s) => coin(s)))

describe('guest watchlist storage', () => {
  beforeEach(() => {
    localStorage.clear()
  })

  it('toggles entries in and out, most recent first', async () => {
    const { toggleGuestWatch, readGuestWatchlist } = await import('./guest-watchlist')
    expect(toggleGuestWatch(coin('bitcoin'))).toBe(true)
    expect(toggleGuestWatch(coin('ethereum'))).toBe(true)
    expect(readGuestWatchlist().map((e) => e.slug)).toEqual(['ethereum', 'bitcoin'])
    expect(toggleGuestWatch(coin('bitcoin'))).toBe(false)
    expect(readGuestWatchlist().map((e) => e.slug)).toEqual(['ethereum'])
  })

  it('ignores corrupt localStorage content instead of throwing', async () => {
    localStorage.setItem(GUEST_WATCHLIST_KEY, '{not json')
    const { readGuestWatchlist } = await import('./guest-watchlist')
    expect(readGuestWatchlist()).toEqual([])
  })
})

describe('mergeGuestWatchlist', () => {
  beforeEach(() => {
    localStorage.clear()
    addMock.mockReset()
    serverListMock.mockReset()
  })

  it('PUTs only slugs the server does not already have (dedupe), then clears local', async () => {
    localStorage.setItem(GUEST_WATCHLIST_KEY, stored(['bitcoin', 'ethereum', 'solana']))
    serverListMock.mockResolvedValue([coin('bitcoin')]) // server already watches bitcoin
    addMock.mockResolvedValue(undefined)

    const { mergeGuestWatchlist } = await import('./guest-watchlist')
    await mergeGuestWatchlist(new QueryClient())

    const added = addMock.mock.calls.map(([slug]) => slug)
    expect(added.sort()).toEqual(['ethereum', 'solana'])
    expect(localStorage.getItem(GUEST_WATCHLIST_KEY)).toBe('[]')
  })

  it('is a no-op with an empty guest set (no API calls)', async () => {
    const { mergeGuestWatchlist } = await import('./guest-watchlist')
    await mergeGuestWatchlist(new QueryClient())
    expect(addMock).not.toHaveBeenCalled()
    expect(serverListMock).not.toHaveBeenCalled()
  })

  it('keeps the guest set when a PUT fails so the next login can retry', async () => {
    localStorage.setItem(GUEST_WATCHLIST_KEY, stored(['bitcoin']))
    serverListMock.mockResolvedValue([])
    addMock.mockRejectedValue(new Error('network down'))

    const { mergeGuestWatchlist } = await import('./guest-watchlist')
    await expect(mergeGuestWatchlist(new QueryClient())).resolves.toBeUndefined()
    expect(localStorage.getItem(GUEST_WATCHLIST_KEY)).toContain('bitcoin')
  })
})
