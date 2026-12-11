import { queryOptions } from '@tanstack/react-query'
import type { Client } from 'openapi-fetch'

import { api, unwrap } from '@/lib/api/client'
import type { paths } from '@/lib/api/schema'

import type {
  AiAnalysisChatRequest,
  AnalysisInterval,
  AnalysisPinnedPaths,
  ScreenerParams,
} from './types'

/**
 * Shared openapi-fetch client re-typed with pinned Market analysis & AI routes
 * until `npm run gen:api` refreshes `schema.d.ts`.
 */
const analysisClient = api as unknown as Client<paths & AnalysisPinnedPaths>

export const analysisKeys = {
  all: ['market', 'analysis'] as const,
  coin: (slug: string, interval: AnalysisInterval, limit: number) =>
    [...analysisKeys.all, 'coin', slug, interval, limit] as const,
  compare: (slugsCsv: string, interval: AnalysisInterval, limit: number) =>
    [...analysisKeys.all, 'compare', slugsCsv, interval, limit] as const,
  models: () => [...analysisKeys.all, 'models'] as const,
  intelligence: (currency: string) =>
    [...analysisKeys.all, 'intelligence', currency.trim().toUpperCase() || 'USD'] as const,
  screener: (params: ScreenerParams) => [...analysisKeys.all, 'screener', params] as const,
}

export const analysisApi = {
  getCoinAnalysis: (slug: string, interval: AnalysisInterval = '1h', limit = 200) =>
    unwrap(
      analysisClient.GET('/api/market/coins/{slug}/analysis', {
        params: { path: { slug }, query: { interval, limit, currency: 'USD' } },
      }),
    ),

  compareCoins: (slugs: string[], interval: AnalysisInterval = '1d', limit = 200) =>
    unwrap(
      analysisClient.GET('/api/market/analysis/compare', {
        params: { query: { slugs: slugs.join(','), interval, limit, currency: 'USD' } },
      }),
    ),

  getModels: () => unwrap(analysisClient.GET('/api/market/analysis/models')),

  getIntelligence: (currency = 'USD') =>
    unwrap(
      analysisClient.GET('/api/market/intelligence', {
        params: { query: { currency: currency.trim().toUpperCase() || 'USD' } },
      }),
    ),

  screenCoins: (params: ScreenerParams = {}) =>
    unwrap(
      analysisClient.GET('/api/market/screener', {
        params: {
          query: {
            ...(params.rsiZone ? { rsiZone: params.rsiZone } : {}),
            ...(params.macdState ? { macdState: params.macdState } : {}),
            ...(params.trend ? { trendSignal: params.trend } : {}),
            ...(params.liquidityTier ? { liquidityTier: params.liquidityTier } : {}),
            ...(params.category ? { category: params.category } : {}),
            currency: params.currency?.trim().toUpperCase() || 'USD',
            ...(params.limit ? { limit: params.limit } : {}),
          },
        },
      }),
    ),

  chat: (body: AiAnalysisChatRequest) =>
    unwrap(analysisClient.POST('/api/market/analysis/chat', { body: body as never })),

  /** Fire-and-forget page-view beacon so Market Trending counters stay fresh. */
  recordView: (slug: string) => {
    void api.POST('/api/market/coins/{slug}/view', { params: { path: { slug } } }).catch(() => {
      // Non-critical telemetry; silently ignore network errors.
    })
  },
}

export const analysisQueries = {
  coin: (slug: string, interval: AnalysisInterval = '1h', limit = 200) =>
    queryOptions({
      queryKey: analysisKeys.coin(slug, interval, limit),
      queryFn: () => analysisApi.getCoinAnalysis(slug, interval, limit),
      staleTime: 60_000,
    }),

  compare: (slugs: string[], interval: AnalysisInterval = '1d', limit = 200) => {
    const normalized = [...slugs].map((s) => s.trim().toLowerCase()).filter(Boolean)
    return queryOptions({
      queryKey: analysisKeys.compare(normalized.join(','), interval, limit),
      queryFn: () => analysisApi.compareCoins(normalized, interval, limit),
      staleTime: 60_000,
    })
  },

  models: () =>
    queryOptions({
      queryKey: analysisKeys.models(),
      queryFn: analysisApi.getModels,
      staleTime: 10 * 60_000,
    }),

  intelligence: (currency = 'USD') =>
    queryOptions({
      queryKey: analysisKeys.intelligence(currency),
      queryFn: () => analysisApi.getIntelligence(currency),
      staleTime: 60_000,
      refetchInterval: 60_000,
    }),

  screener: (params: ScreenerParams = {}) => {
    const normalized: ScreenerParams = {
      ...(params.rsiZone ? { rsiZone: params.rsiZone } : {}),
      ...(params.macdState ? { macdState: params.macdState } : {}),
      ...(params.trend ? { trend: params.trend } : {}),
      ...(params.liquidityTier ? { liquidityTier: params.liquidityTier } : {}),
      ...(params.category ? { category: params.category } : {}),
      ...(params.interval ? { interval: params.interval } : {}),
      currency: params.currency?.trim().toUpperCase() || 'USD',
      ...(params.limit ? { limit: params.limit } : {}),
    }
    return queryOptions({
      queryKey: analysisKeys.screener(normalized),
      queryFn: () => analysisApi.screenCoins(normalized),
      staleTime: 60_000,
    })
  },
}
