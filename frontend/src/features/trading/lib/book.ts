import { dec } from './math'
import type { TradingDepth } from '../api/types'

/**
 * Pure order-book projections: cumulative depth rows, spread, and sequence-gap
 * detection for the hub's full-snapshot depth stream.
 */

export type BookRow = {
  price: string
  quantity: string
  /** Cumulative quantity from the best level down to (and including) this row. */
  cumulative: string
  /** 0–1 share of the deepest cumulative — the depth-bar width. */
  share: number
}

/**
 * Builds display rows for one side. `levels` must be best-first (asks ascending,
 * bids descending per the contract). Each level is the wire `[price, quantity]`
 * string pair (DepthDto.bids/asks: string[][]).
 */
export function bookRows(levels: string[][], maxRows: number): BookRow[] {
  const rows: BookRow[] = []
  let cumulative = dec('0')!
  for (const level of levels.slice(0, maxRows)) {
    const price = level[0]
    const quantity = level[1]
    if (price === undefined || quantity === undefined) continue
    const q = dec(quantity)
    if (!q) continue
    cumulative = cumulative.plus(q)
    rows.push({ price, quantity, cumulative: cumulative.toFixed(), share: 0 })
  }
  const deepest = rows.length > 0 ? dec(rows[rows.length - 1]!.cumulative) : null
  if (deepest && deepest.gt(0)) {
    for (const row of rows) {
      const c = dec(row.cumulative)!
      row.share = c.div(deepest).toDecimalPlaces(4).toNumber()
    }
  }
  return rows
}

/** Best bid / best ask / absolute spread of a depth snapshot (null when empty). */
export function spreadOf(depth: TradingDepth | null): {
  bestBid: string | null
  bestAsk: string | null
  spread: string | null
} {
  if (!depth || depth.bids.length === 0 || depth.asks.length === 0) {
    return { bestBid: null, bestAsk: null, spread: null }
  }
  const bid = dec(depth.bids[0]?.[0])
  const ask = dec(depth.asks[0]?.[0])
  if (!bid || !ask) return { bestBid: null, bestAsk: null, spread: null }
  return {
    bestBid: depth.bids[0]![0]!,
    bestAsk: depth.asks[0]![0]!,
    spread: ask.minus(bid).toFixed(),
  }
}

/**
 * Sequence check for `DepthUpdated` full snapshots: the hub must deliver every
 * sequence after the last applied one. Anything more than +1 ahead means we
 * missed a snapshot → REST resync required before trusting the stream again.
 */
export function hasSequenceGap(lastSequence: number | undefined, incoming: number): boolean {
  if (lastSequence === undefined) return false // first snapshot after (re)connect
  return incoming > lastSequence + 1
}
