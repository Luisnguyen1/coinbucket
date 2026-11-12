import { queryOptions } from '@tanstack/react-query'

import { api, unwrap } from '@/lib/api/client'

import type {
  CancelAllResponse,
  OrderActionResponse,
  PairTicker,
  PlaceOrderRequest,
  PlaceOrderResponse,
  TradingInterval,
  TradingOrder,
  TradingPagedResult,
  UserTrade,
} from './types'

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
// Raw calls (typed through the shared openapi-fetch client — schema.d.ts is the
// single source of truth for paths, params and response shapes)
// ---------------------------------------------------------------------------

// Order/trade responses come back as the raw schema types (enum-ish fields are
// plain `string` in OpenAPI); re-assert the wire vocabulary from types.ts here —
// this is the single narrowing point, guaranteed by TradingEnumNames.
export const tradingApi = {
  pairs: () => unwrap(api.GET('/api/trading/pairs')),
  depth: (pair: string, level: DepthLevel) =>
    unwrap(
      api.GET('/api/trading/pairs/{symbol}/depth', {
        params: { path: { symbol: pair }, query: { level } },
      }),
    ),
  trades: (pair: string, limit = 500) =>
    unwrap(
      api.GET('/api/trading/pairs/{symbol}/trades', {
        params: { path: { symbol: pair }, query: { limit } },
      }),
    ),
  ticker: (pair: string) =>
    unwrap(api.GET('/api/trading/pairs/{symbol}/ticker', { params: { path: { symbol: pair } } })),
  candles: (pair: string, interval: TradingInterval, limit = 500) =>
    unwrap(
      api.GET('/api/trading/pairs/{symbol}/candles', {
        params: { path: { symbol: pair }, query: { interval, limit } },
      }),
    ),

  fees: () => unwrap(api.GET('/api/trading/fees')),
  myAssets: () => unwrap(api.GET('/api/trading/my/assets')),
  openOrders: async (pair?: string): Promise<TradingOrder[]> =>
    (await unwrap(
      api.GET('/api/trading/orders/open', { params: { query: { pair } } }),
    )) as TradingOrder[],
  orderHistory: async (
    pair: string | undefined,
    page: number,
    pageSize: number,
  ): Promise<TradingPagedResult<TradingOrder>> =>
    (await unwrap(
      api.GET('/api/trading/orders/history', { params: { query: { pair, page, pageSize } } }),
    )) as TradingPagedResult<TradingOrder>,
  tradeHistory: async (
    pair: string | undefined,
    page: number,
    pageSize: number,
  ): Promise<TradingPagedResult<UserTrade>> =>
    (await unwrap(
      api.GET('/api/trading/trades/history', { params: { query: { pair, page, pageSize } } }),
    )) as TradingPagedResult<UserTrade>,

  placeOrder: (body: PlaceOrderRequest, idempotencyKey: string) =>
    unwrap(
      api.POST('/api/trading/orders', {
        body,
        headers: { 'Idempotency-Key': idempotencyKey },
      }),
    ) as Promise<PlaceOrderResponse>,
  cancelOrder: (orderId: string) =>
    unwrap(
      api.DELETE('/api/trading/orders/{orderId}', { params: { path: { orderId } } }),
    ) as Promise<OrderActionResponse>,
  cancelAll: (pair?: string, side?: 'buy' | 'sell') =>
    unwrap(api.DELETE('/api/trading/orders', { params: { query: { pair, side } } })) as Promise<
      CancelAllResponse | undefined
    >,
  amendOrder: (orderId: string, quantity: string) =>
    unwrap(
      api.PATCH('/api/trading/orders/{orderId}', {
        params: { path: { orderId } },
        body: { quantity },
      }),
    ) as Promise<OrderActionResponse>,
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
