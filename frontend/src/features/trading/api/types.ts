/**
 * Hand-written types for the pinned trading API contract (docs/plan, Wave 3B).
 *
 * The backend trading module is being built in parallel; these types are the single
 * reconciliation point when `npm run gen:api` finally picks up the trading endpoints:
 * swap the definitions for `Schemas['TradingXxx']` aliases in `src/lib/api/types.ts`
 * and fix any drift here. Names to reconcile at integration:
 *   TradingPair, TradingDepth, PriceLevel, PublicTrade, PairTicker, TradingCandle,
 *   PlaceOrderRequest, PlaceOrderResponse, TradingOrder, OrderStatus, UserTrade,
 *   TradingFees, MyAssets, AssetBalance, EstimatedUsd + the /hubs/exchange payloads
 *   (DepthUpdated, TradesUpdated, TickerUpdated, OrderUpdated, MyTradeExecuted,
 *   BalancesChanged).
 *
 * Contract rule: every price and quantity is a decimal STRING on the wire.
 * All math happens through decimal.js (`features/trading/lib/math.ts`), never float.
 */

// ---------------------------------------------------------------------------
// Reference data
// ---------------------------------------------------------------------------

export type PairStatus = 'trading' | 'halted'

export type TradingPair = {
  symbol: string // e.g. "btcusdt" — the URL-safe id used by /trade/$pair
  baseAsset: string // "BTC"
  quoteAsset: string // "USDT"
  status: PairStatus
  /** Minimum price increment, e.g. "0.01". Prices must be a multiple of this. */
  tickSize: string
  /** Minimum quantity increment, e.g. "0.00001". */
  stepSize: string
  /** Minimum order value (price × quantity), e.g. "5" (in quote asset). */
  minNotional: string
}

/** One aggregated price level: [price, quantity], both decimal strings. */
export type PriceLevel = [price: string, quantity: string]

export type TradingDepth = {
  lastSequence: number
  /** Best-first descending (highest bid first). */
  bids: PriceLevel[]
  /** Best-first ascending (lowest ask first). */
  asks: PriceLevel[]
}

export type TradeSide = 'buy' | 'sell'

export type PublicTrade = {
  id: string
  price: string
  quantity: string
  side: TradeSide
  /** Unix milliseconds. */
  timestamp: number
}

export type PairTicker = {
  lastPrice: string
  /** Fraction (0.0123 = +1.23%), not percent. */
  changePct: number
  high: string
  low: string
  volumeBase: string
  volumeQuote: string
  bestBid: string
  bestAsk: string
}

export type TradingInterval = '1m' | '5m' | '15m' | '1h' | '4h' | '1d'

export type TradingCandle = {
  /** Unix seconds — bucket start. */
  time: number
  open: string
  high: string
  low: string
  close: string
  volume: string
}

// ---------------------------------------------------------------------------
// Orders & account
// ---------------------------------------------------------------------------

export type OrderSide = 'buy' | 'sell'
/** Wire form uses "stop-limit" (dash), per the pinned contract. */
export type OrderType = 'limit' | 'market' | 'stop-limit'
export type TimeInForce = 'gtc' | 'ioc' | 'fok'
/** Self-trade prevention mode. */
export type StpMode = 'cancel_newer' | 'cancel_older' | 'cancel_both' | 'none'

export type PlaceOrderRequest = {
  pair: string
  side: OrderSide
  type: OrderType
  timeInForce: TimeInForce
  quantity: string
  price?: string
  stopPrice?: string
  stp?: string
  clientOrderId?: string
}

/** 202 Accepted body. A `reason` code means the matching engine rejected the order. */
export type PlaceOrderResponse = {
  orderId: string
  clientOrderId: string
  pair: string
  status: OrderStatus
  reason?: string
}

export type OrderStatus =
  'pending' | 'new' | 'partially_filled' | 'filled' | 'canceled' | 'rejected' | 'expired'

export type TradingOrder = {
  orderId: string
  clientOrderId?: string
  pair: string
  side: OrderSide
  type: OrderType
  timeInForce: TimeInForce
  price: string
  stopPrice?: string
  quantity: string
  filledQuantity: string
  /** Quote-asset value (price × quantity) for market orders this may be an estimate. */
  total?: string
  status: OrderStatus
  reason?: string
  /** ISO 8601 / unix ms — reconcile with the generated schema at integration. */
  createdAt: string
  updatedAt?: string
}

export type UserTrade = {
  id: string
  orderId: string
  pair: string
  side: OrderSide
  /** maker or taker — drives the fee rate applied. */
  role: 'maker' | 'taker'
  price: string
  quantity: string
  /** Quote-asset value of the fill (price × quantity, before fee). */
  total: string
  fee: string
  feeAsset: string
  timestamp: string
}

export type TradingFees = {
  tier: number
  makerRate: number
  takerRate: number
}

export type AssetBalance = {
  assetCode: string
  available: string
  locked: string
}

export type EstimatedUsd = {
  total: string
  perAsset: Record<string, string>
}

export type MyAssets = {
  balances: AssetBalance[]
  estimatedUsd: EstimatedUsd
}

/** Contract paging shape: `{ items, total }` (leaner than the market PagedResult). */
export type TradingPagedResult<T> = {
  items: T[]
  total: number
}

// ---------------------------------------------------------------------------
// /hubs/exchange payloads (not part of the OpenAPI document)
// ---------------------------------------------------------------------------

/** Full top-20 replacement snapshot per pair; resync via REST when the sequence gaps. */
export type DepthUpdated = {
  pair: string
  lastSequence: number
  bids: PriceLevel[]
  asks: PriceLevel[]
}

export type TradesUpdated = {
  pair: string
  trade: PublicTrade
}

export type TickerUpdated = {
  pair: string
  stats: PairTicker
}

export type OrderUpdated = {
  order: TradingOrder
}

export type MyTradeExecuted = {
  trade: UserTrade
}

export type BalancesChanged = {
  balances: AssetBalance[]
}
