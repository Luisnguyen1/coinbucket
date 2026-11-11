import { useQuery } from '@tanstack/react-query'

import type { TradingInterval } from '../api/types'
import { tradingQueries, type DepthLevel } from '../api/trading-api'

/** Public + authenticated query hooks for the trading terminal. */

export function useTradingPairs() {
  return useQuery(tradingQueries.pairs())
}

export function usePairTicker(pair: string) {
  return useQuery({ ...tradingQueries.ticker(pair), placeholderData: (prev) => prev })
}

export function useAllPairTickers() {
  return useQuery(tradingQueries.tickers())
}

export function useTradingCandles(pair: string, interval: TradingInterval) {
  return useQuery(tradingQueries.candles(pair, interval))
}

export function useTradingFees(enabled: boolean) {
  return useQuery({ ...tradingQueries.fees(), enabled })
}

export function useMyAssets(enabled: boolean) {
  return useQuery({ ...tradingQueries.assets(), enabled })
}

export function useOpenOrders(pair: string | undefined, enabled: boolean) {
  return useQuery({ ...tradingQueries.openOrders(pair), enabled })
}

export function useOrderHistory(
  pair: string | undefined,
  page: number,
  pageSize: number,
  enabled: boolean,
) {
  return useQuery({ ...tradingQueries.orderHistory(pair, page, pageSize), enabled })
}

export function useTradeHistory(
  pair: string | undefined,
  page: number,
  pageSize: number,
  enabled: boolean,
) {
  return useQuery({ ...tradingQueries.tradeHistory(pair, page, pageSize), enabled })
}

export type { DepthLevel }
