import { queryOptions } from '@tanstack/react-query'

import type {
  MyAssets,
  PairTicker,
  PlaceOrderRequest,
  PlaceOrderResponse,
  PublicTrade,
  TradingCandle,
  TradingDepth,
  TradingFees,
  TradingInterval,
  TradingOrder,
  TradingPair,
  TradingPagedResult,
  UserTrade,
} from './types'
import { tradingHttp } from './http'

/** Depth level supported by both the REST endpoint and the hub's full-snapshot push. */
export type DepthLevel = 5 | 20

export type OrdersPage = { page: number; pageSize: number }

/**
 * TanStack Query key factory — every trading query, mutation and hub patch goes
 * through these keys.
 */
export const tradingKeys = {
  all: ['trading'] as const,
  pairs: () => [...tradingKeys.all, 'pairs'] as const,
  /** Ticker per pair, kept live by hub `TickerUpdated` patches. */
  ticker: (pair: string) => [...tradingKeys.all, 'ticker', pair] as const,
  /** All-pairs ticker map for the pair selector (fetched once, patched by the hub). */
  tickers: () => [...tradingKeys.all, 'tickers'] as const,
  trades: (pair: string) => [...tradingKeys.all, 'trades', pair] as const,
  candles: (pair: string, interval: TradingInterval) =>
    [...tradingKeys.all, 'candles', pair, interval] as const,
  fees: () => [...tradingKeys.all, 'fees'] as const,
  assets: () => [...tradingKeys.all, 'assets'] as const,
  orders: {
    all: () => [...tradingKeys.all, 'orders'] as const,
    open: (pair: string | undefined) =>
      [...tradingKeys.orders.all(), 'open', pair ?? 'all'] as const,
    history: (pair: string | undefined, page: number, pageSize: number) =>
      [...tradingKeys.orders.all(), 'history', pair ?? 'all', page, pageSize] as const,
  },
  tradeHistoryAll: () => [...tradingKeys.all, 'trade-history'] as const,
  tradeHistory: (pair: string | undefined, page: number, pageSize: number) =>
    [...tradingKeys.tradeHistoryAll(), pair ?? 'all', page, pageSize] as const,
}

// ---------------------------------------------------------------------------
// Raw calls
// ---------------------------------------------------------------------------

export const tradingApi = {
  pairs: () => tradingHttp.get<TradingPair[]>('/api/trading/pairs'),
  depth: (pair: string, level: DepthLevel) =>
    tradingHttp.get<TradingDepth>(`/api/trading/pairs/${pair}/depth?level=${level}`),
  trades: (pair: string, limit = 500) =>
    tradingHttp.get<PublicTrade[]>(`/api/trading/pairs/${pair}/trades?limit=${limit}`),
  ticker: (pair: string) => tradingHttp.get<PairTicker>(`/api/trading/pairs/${pair}/ticker`),
  candles: (pair: string, interval: TradingInterval, limit = 500) =>
    tradingHttp.get<TradingCandle[]>(
      `/api/trading/pairs/${pair}/candles?interval=${interval}&limit=${limit}`,
    ),

  fees: () => tradingHttp.get<TradingFees>('/api/trading/fees'),
  myAssets: () => tradingHttp.get<MyAssets>('/api/trading/my/assets'),
  openOrders: (pair?: string) =>
    tradingHttp.get<TradingOrder[]>(`/api/trading/orders/open${pair ? `?pair=${pair}` : ''}`),
  orderHistory: (pair: string | undefined, page: number, pageSize: number) =>
    tradingHttp.get<TradingPagedResult<TradingOrder>>(
      `/api/trading/orders/history?${toQuery({ pair, page, pageSize })}`,
    ),
  tradeHistory: (pair: string | undefined, page: number, pageSize: number) =>
    tradingHttp.get<TradingPagedResult<UserTrade>>(
      `/api/trading/trades/history?${toQuery({ pair, page, pageSize })}`,
    ),

  placeOrder: (body: PlaceOrderRequest, idempotencyKey: string) =>
    tradingHttp.post<PlaceOrderResponse>('/api/trading/orders', body, {
      'Idempotency-Key': idempotencyKey,
    }),
  cancelOrder: (id: string) => tradingHttp.delete<unknown>(`/api/trading/orders/${id}`),
  cancelAll: (pair?: string, side?: 'buy' | 'sell') =>
    tradingHttp.delete<unknown>(`/api/trading/orders?${toQuery({ pair, side })}`),
  amendOrder: (id: string, quantity: string) =>
    tradingHttp.patch<TradingOrder>(`/api/trading/orders/${id}`, { quantity }),
}

function toQuery(params: Record<string, string | number | undefined>): string {
  const search = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== '') search.set(key, String(value))
  }
  return search.toString()
}

// ---------------------------------------------------------------------------
// Query options
// ---------------------------------------------------------------------------

export const tradingQueries = {
  pairs: () =>
    queryOptions({ queryKey: tradingKeys.pairs(), queryFn: tradingApi.pairs, staleTime: 60_000 }),
  ticker: (pair: string) =>
    queryOptions({
      queryKey: tradingKeys.ticker(pair),
      queryFn: () => tradingApi.ticker(pair),
      // Live via the hub; REST is only the seed.
      refetchInterval: 30_000,
    }),
  tickers: () =>
    queryOptions({
      queryKey: tradingKeys.tickers(),
      queryFn: async () => {
        const pairs = await tradingApi.pairs()
        const entries = await Promise.all(
          pairs.map(async (pair) => [pair.symbol, await tradingApi.ticker(pair.symbol)] as const),
        )
        return Object.fromEntries(entries) as Record<string, PairTicker>
      },
      staleTime: 30_000,
      refetchInterval: 60_000,
    }),
  trades: (pair: string) =>
    queryOptions({
      queryKey: tradingKeys.trades(pair),
      queryFn: () => tradingApi.trades(pair),
      staleTime: Infinity,
    }),
  candles: (pair: string, interval: TradingInterval) =>
    queryOptions({
      queryKey: tradingKeys.candles(pair, interval),
      queryFn: () => tradingApi.candles(pair, interval),
      staleTime: 15_000,
    }),
  fees: () => queryOptions({ queryKey: tradingKeys.fees(), queryFn: tradingApi.fees }),
  assets: () =>
    queryOptions({
      queryKey: tradingKeys.assets(),
      queryFn: tradingApi.myAssets,
      // Live via hub BalancesChanged; REST is the seed.
      refetchInterval: 60_000,
    }),
  openOrders: (pair: string | undefined) =>
    queryOptions({
      queryKey: tradingKeys.orders.open(pair),
      queryFn: () => tradingApi.openOrders(pair),
      refetchInterval: 60_000,
    }),
  orderHistory: (pair: string | undefined, page: number, pageSize: number) =>
    queryOptions({
      queryKey: tradingKeys.orders.history(pair, page, pageSize),
      queryFn: () => tradingApi.orderHistory(pair, page, pageSize),
      placeholderData: (previous) => previous,
    }),
  tradeHistory: (pair: string | undefined, page: number, pageSize: number) =>
    queryOptions({
      queryKey: tradingKeys.tradeHistory(pair, page, pageSize),
      queryFn: () => tradingApi.tradeHistory(pair, page, pageSize),
      placeholderData: (previous) => previous,
    }),
}
