import { queryOptions } from '@tanstack/react-query'
import type { Client } from 'openapi-fetch'

import { api, unwrap } from '@/lib/api/client'
import type { paths } from '@/lib/api/schema'

import type { PortfolioPinnedPaths } from './types'

/**
 * The shared openapi-fetch client re-typed with the pinned portfolio routes
 * (wallet-feature pattern) until the next schema regeneration reconciles them.
 */
const portfolioClient = api as unknown as Client<paths & PortfolioPinnedPaths>

/** Range choices offered by the page; backend clamps days to 1..365. */
export const PORTFOLIO_RANGES = [7, 30, 90] as const
export type PortfolioRange = (typeof PORTFOLIO_RANGES)[number]

/** Query key factory — portfolio queries live under ['trading', 'portfolio'] (trading module). */
export const portfolioKeys = {
  all: ['trading', 'portfolio'] as const,
  summary: () => [...portfolioKeys.all, 'summary'] as const,
  history: (days: number) => [...portfolioKeys.all, 'history', days] as const,
}

export const portfolioApi = {
  summary: () => unwrap(portfolioClient.GET('/api/trading/portfolio')),
  history: (days: number) =>
    unwrap(portfolioClient.GET('/api/trading/portfolio/history', { params: { query: { days } } })),
}

export const portfolioQueries = {
  summary: () =>
    queryOptions({
      queryKey: portfolioKeys.summary(),
      queryFn: portfolioApi.summary,
      // Live valuation; poll gently while the page is open.
      refetchInterval: 30_000,
    }),
  history: (days: PortfolioRange) =>
    queryOptions({
      queryKey: portfolioKeys.history(days),
      queryFn: () => portfolioApi.history(days),
      // Daily-downsampled history: no reason to poll faster than the snapshot worker.
      refetchInterval: 5 * 60_000,
    }),
}
