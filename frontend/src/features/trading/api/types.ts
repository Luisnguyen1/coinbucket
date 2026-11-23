/**
 * Trading API types — aliases over the generated OpenAPI schema (`npm run gen:api`
 * → src/lib/api/schema.d.ts). If the backend renames a schema, fix the mapping
 * here instead of across the terminal.
 *
 * Wire conventions (verified against the live API 2026-11 + backend source):
 * - Every price/quantity is a decimal STRING (ADR-0005). All math goes through
 *   decimal.js (`features/trading/lib/math.ts`), never float.
 * - `TickerDto.changePercent` is a PERCENT value ("1.5" = +1.5%), not a fraction
 *   (backend `ExchangeMarketState.BuildTicker`: Round((last-open)/open*100, 4)).
 * - `PublicTradeItemDto.timestamp`, order/trade times: ISO-8601 STRINGS
 *   (e.g. "2026-11-11T23:48:52.2115965+00:00").
 * - `CandleDto.openTime` is unix MILLISECONDS (int64), e.g. 1794440820000.
 * - Pair symbols are UPPERCASE on the wire ("BTCUSDT"); REST market-data paths
 *   normalize case server-side, hub group names uppercase too.
 * - Enum wire words are camelCase (`TradingEnumNames`): "stopLimit" (not
 *   "stop-limit"), "partiallyFilled" (not "partially_filled"), "cancelNewest",
 *   tif "gtc"/"ioc"/"fok"/"postOnly", status also "pendingTrigger".
 */
import type { components } from '@/lib/api/schema'

type Schemas = components['schemas']

// ---------------------------------------------------------------------------
// Reference data (GET /api/trading/pairs, …/depth, …/trades, …/ticker, …/candles)
// ---------------------------------------------------------------------------

export type TradingPair = Schemas['PublicPairDto']

/** One aggregated price level: [price, quantity], both decimal strings. */
export type PriceLevel = [price: string, quantity: string]

/** DepthDto: pair + sequence + best-first levels (bids desc, asks asc). */
export type TradingDepth = Schemas['DepthDto']

export type PublicTrade = Schemas['PublicTradeItemDto']

/**
 * TickerDto. `changePercent` is already ×100 — see `percentOf` in lib/math for
 * parsing and the percent-scale display math.
 */
export type PairTicker = Schemas['TickerDto']

export type TradingInterval = '1m' | '5m' | '15m' | '1h' | '4h' | '1d'

/** CandleDto: `openTime` is unix ms, OHLC strings, volume in `volumeBase`. */
export type TradingCandle = Schemas['CandleDto']

// ---------------------------------------------------------------------------
// Orders & account
// ---------------------------------------------------------------------------

/** Wire vocabulary of the order enums (backend TradingEnumNames). */
export type OrderSide = 'buy' | 'sell'
export type OrderType = 'limit' | 'market' | 'stopLimit'
export type TimeInForce = 'gtc' | 'ioc' | 'fok' | 'postOnly'
export type StpMode = 'none' | 'cancelNewest' | 'cancelOldest' | 'cancelBoth'
export type OrderStatus =
  'new' | 'partiallyFilled' | 'filled' | 'canceled' | 'rejected' | 'expired' | 'pendingTrigger'

/** OrderDto with the enum-ish strings narrowed to the wire vocabulary above. */
export type TradingOrder = Omit<Schemas['OrderDto'], 'side' | 'type' | 'timeInForce' | 'status'> & {
  side: OrderSide
  type: OrderType
  timeInForce: TimeInForce
  status: OrderStatus
}

/**
 * PlaceOrderRequest narrowed to the wire vocabulary. Nullables are required on
 * the wire: market orders send timeInForce/price/stopPrice null (the backend
 * rejects a market order that carries any of them).
 */
export type PlaceOrderRequest = Omit<
  Schemas['PlaceOrderRequest'],
  'side' | 'type' | 'timeInForce' | 'stp'
> & {
  side: OrderSide
  type: OrderType
  timeInForce: TimeInForce | null
  stp: StpMode | null
}

/** 202 Accepted body of POST /api/trading/orders. A `reason` means the engine rejected it. */
export type PlaceOrderResponse = Schemas['PlacedOrderDto']

/** 202 body of DELETE /api/trading/orders/{orderId}. */
export type OrderActionResponse = Schemas['OrderActionDto']

/** 202 body of DELETE /api/trading/orders (cancel-all). */
export type CancelAllResponse = Schemas['CancelAllResultDto']

/** MyTradeDto with role/side narrowed. No `total` on the wire — derive price × quantity. */
export type UserTrade = Omit<Schemas['MyTradeDto'], 'role' | 'side'> & {
  role: 'maker' | 'taker'
  side: OrderSide
}

/** MyFeesDto: rates are integer BASIS POINTS (10 bps = 0.1% = 0.001 fraction). */
export type TradingFees = Schemas['MyFeesDto']

export type AssetBalance = Schemas['AssetBalanceDto']

/** MyAssetsDto: estimatedUsdTotal + estimatedUsdPerAsset map. */
export type MyAssets = Schemas['MyAssetsDto']

/**
 * Paging shape of the trading history endpoints (PagedResultOfOrderDto /
 * PagedResultOfMyTradeDto): `{ items, page, pageSize, totalCount }` — same
 * `totalCount` field as the market module's PagedResult.
 */
export type TradingPagedResult<T> = {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
}

// ---------------------------------------------------------------------------
// /hubs/exchange payloads (not part of the OpenAPI document — mirror ExchangeHub.cs)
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

/** TickerUpdated.stats lacks the `pair` field the REST TickerDto carries. */
export type TickerUpdated = {
  pair: string
  stats: Omit<PairTicker, 'pair'>
}

/** FLAT OrderDto — no wrapper object (unlike the original pinned assumption). */
export type OrderUpdated = TradingOrder

/** FLAT MyTradeDto — no wrapper object. */
export type MyTradeExecuted = UserTrade

/** BalancesChanged: amounts are decimal strings, no estimatedUsd on the push. */
export type BalancesChanged = {
  balances: {
    assetCode: string
    available: string
    locked: string
  }[]
}
