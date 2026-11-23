import { useQuery } from '@tanstack/react-query'

import { portfolioQueries, type PortfolioRange } from '../api/portfolio-api'

/** Live portfolio value + 24h change + snapshot availability. */
export function usePortfolio(enabled: boolean) {
  return useQuery({ ...portfolioQueries.summary(), enabled })
}

/** Daily portfolio history for the chart. */
export function usePortfolioHistory(days: PortfolioRange, enabled: boolean) {
  return useQuery({ ...portfolioQueries.history(days), enabled })
}
