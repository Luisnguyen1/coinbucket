import { keepPreviousData, useMutation, useQuery } from '@tanstack/react-query'

import { analysisApi, analysisQueries } from './analysis-api'
import type { AiAnalysisChatRequest, AnalysisInterval, ScreenerParams } from './types'

export function useCoinAnalysis(
  slug: string,
  interval: AnalysisInterval = '1h',
  limit = 200,
) {
  return useQuery({
    ...analysisQueries.coin(slug, interval, limit),
    enabled: Boolean(slug),
    placeholderData: keepPreviousData,
  })
}

export function useCoinComparison(
  slugs: string[],
  interval: AnalysisInterval = '1h',
  limit = 200,
) {
  const cleanSlugs = slugs.map((s) => s.trim().toLowerCase()).filter(Boolean)
  return useQuery({
    ...analysisQueries.compare(cleanSlugs, interval, limit),
    enabled: cleanSlugs.length >= 2,
    placeholderData: keepPreviousData,
  })
}

export function useAiModels() {
  return useQuery(analysisQueries.models())
}

export function useMarketIntelligence(currency = 'USD') {
  return useQuery({
    ...analysisQueries.intelligence(currency),
    placeholderData: keepPreviousData,
  })
}

export function useCoinScreener(params: ScreenerParams = {}) {
  return useQuery({
    ...analysisQueries.screener(params),
    placeholderData: keepPreviousData,
  })
}

export function useAiAnalysisChat() {
  return useMutation({
    mutationFn: (body: AiAnalysisChatRequest) => analysisApi.chat(body),
  })
}
