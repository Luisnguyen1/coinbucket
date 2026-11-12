import type { PublicTrade, TradingDepth } from '../api/types'
import { hasSequenceGap } from './book'

/**
 * Per-pair live feed store for the exchange hub. Hub messages land in pending
 * buffers; a scheduled flush (requestAnimationFrame, 100ms fallback) commits them
 * and notifies subscribers ONCE per frame — no per-message React state storms.
 * Consumed through `useSyncExternalStore` snapshots that are stable between
 * flushes (identity changes only when the data changes).
 */

export type FeedSnapshot = {
  /** Depth snapshot (already truncated to the UI level); null until seeded. */
  book: TradingDepth | null
  /** Newest-first public trades, capped. */
  trades: readonly PublicTrade[]
  /** The single most recent trade (drives the chart's live-candle merge + flash). */
  lastTrade: PublicTrade | null
  /** True when a sequence gap was detected and a REST resync is required. */
  needsResync: boolean
}

const MAX_TRADES = 500
const FLUSH_FALLBACK_MS = 100

export class ExchangeFeedStore {
  private book: TradingDepth | null = null
  private trades: PublicTrade[] = []
  private pendingDepth: TradingDepth | null = null
  private pendingTrades: PublicTrade[] = []
  private needsResync = false
  /**
   * Sequence of the last RECEIVED hub snapshot (not the last applied one):
   * several snapshots can land inside one frame, so contiguity must be checked
   * per message, not per flush.
   */
  private lastReceivedSequence: number | undefined
  private scheduled = false
  private snapshot: FeedSnapshot = { book: null, trades: [], lastTrade: null, needsResync: false }
  private readonly listeners = new Set<() => void>()

  /** Hub handler: full top-N depth snapshot (replace). */
  pushDepth(depth: TradingDepth): void {
    if (hasSequenceGap(this.lastReceivedSequence, depth.lastSequence)) {
      this.needsResync = true // missed snapshot(s): hold the last good book
    }
    this.lastReceivedSequence = depth.lastSequence
    this.pendingDepth = depth
    this.scheduleFlush()
  }

  /** Hub handler: a single executed trade. */
  pushTrade(trade: PublicTrade): void {
    if (this.trades[0]?.id === trade.id || this.pendingTrades.some((t) => t.id === trade.id)) return
    this.pendingTrades.push(trade)
    this.scheduleFlush()
  }

  /**
   * REST seed (initial load, pair switch, reconnect or sequence-gap resync).
   * Sequence continuity is re-anchored to the seeded snapshot.
   */
  seed(seed: { depth?: TradingDepth | null; trades?: PublicTrade[] }): void {
    if (seed.depth !== undefined) {
      this.book = seed.depth
      this.lastReceivedSequence = seed.depth?.lastSequence
      this.pendingDepth = null
      this.needsResync = false
    }
    if (seed.trades !== undefined) {
      this.trades = dedupeNewestFirst(seed.trades).slice(0, MAX_TRADES)
      this.pendingTrades = []
    }
    this.commit()
  }

  /** Drops all state (pair switch) without notifying — a seed follows immediately. */
  reset(): void {
    this.book = null
    this.trades = []
    this.pendingDepth = null
    this.pendingTrades = []
    this.needsResync = false
    this.lastReceivedSequence = undefined
    this.commit()
  }

  /** Signal for the hook to schedule a REST resync (checked after each push). */
  pendingDepthHasGap(): boolean {
    return this.needsResync
  }

  /** Consumes and applies pending buffers; called from the scheduled flush. */
  flush(): void {
    if (this.pendingDepth) {
      if (!this.needsResync) {
        this.book = this.pendingDepth
      }
      // While a resync is pending, snapshots are buffered until the seed lands.
      this.pendingDepth = null
    }
    if (this.pendingTrades.length > 0) {
      const merged = [...this.pendingTrades, ...this.trades]
      this.trades = dedupeNewestFirst(merged).slice(0, MAX_TRADES)
      this.pendingTrades = []
    }
    this.commit()
  }

  /** useSyncExternalStore plumbing. */
  subscribe = (listener: () => void): (() => void) => {
    this.listeners.add(listener)
    return () => this.listeners.delete(listener)
  }

  getSnapshot = (): FeedSnapshot => this.snapshot

  /** Test/inspection helper. */
  destroy(): void {
    this.listeners.clear()
  }

  private scheduleFlush(): void {
    if (this.scheduled) return
    this.scheduled = true
    const run = () => {
      this.scheduled = false
      this.flush()
    }
    if (typeof requestAnimationFrame === 'function') requestAnimationFrame(run)
    else setTimeout(run, FLUSH_FALLBACK_MS)
  }

  private commit(): void {
    const lastTrade = this.trades[0] ?? null
    this.snapshot = {
      book: this.book,
      trades: this.trades,
      lastTrade,
      needsResync: this.needsResync,
    }
    for (const listener of this.listeners) listener()
  }
}

/**
 * Newest-first merge: sort by timestamp (desc) then keep the first occurrence
 * per id. Timestamps are ISO-8601 strings — compare via Date.parse (string
 * subtraction would be NaN).
 */
function dedupeNewestFirst(trades: PublicTrade[]): PublicTrade[] {
  const sorted = [...trades].sort((a, b) => Date.parse(b.timestamp) - Date.parse(a.timestamp))
  const seen = new Set<string>()
  const out: PublicTrade[] = []
  for (const trade of sorted) {
    if (seen.has(trade.id)) continue
    seen.add(trade.id)
    out.push(trade)
  }
  return out
}
