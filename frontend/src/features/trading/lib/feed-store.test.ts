import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

import type { PublicTrade, TradingDepth } from '../api/types'
import { ExchangeFeedStore } from './feed-store'

/** Deterministic flushes: rAF → macrotask we can await. */
function flushFrames(frames = 2): Promise<void> {
  return new Promise((resolve) => setTimeout(resolve, frames * 16))
}

function depth(lastSequence: number): TradingDepth {
  return {
    pair: 'BTCUSDT',
    lastSequence,
    bids: [['99.00', '1']],
    asks: [['100.00', '2']],
  }
}

/** Wire trade timestamps are ISO-8601 strings (unix-ms epoch base for ordering). */
const EPOCH = Date.UTC(2026, 10, 11, 23, 48, 0)
function iso(msOffset: number): string {
  return new Date(EPOCH + msOffset).toISOString()
}

function trade(id: string, price: string, msOffset: number): PublicTrade {
  return { id, price, quantity: '1', side: 'buy', timestamp: iso(msOffset) }
}

describe('ExchangeFeedStore (hub feed batching + depth resync)', () => {
  beforeEach(() => {
    vi.stubGlobal(
      'requestAnimationFrame',
      (callback: FrameRequestCallback) =>
        setTimeout(() => callback(performance.now()), 0) as unknown as number,
    )
  })
  afterEach(() => vi.unstubAllGlobals())

  it('commits multiple hub messages in a single flush (no per-message notifies)', async () => {
    const store = new ExchangeFeedStore()
    const listener = vi.fn()
    store.subscribe(listener)

    store.seed({ depth: depth(1), trades: [trade('a', '1', 0)] })
    const seedNotifies = listener.mock.calls.length // seed commits synchronously

    store.pushDepth(depth(2))
    store.pushDepth(depth(3)) // still pending — one frame, one commit
    store.pushTrade(trade('b', '2', 1_000))
    store.pushTrade(trade('c', '3', 2_000))

    await flushFrames()
    expect(listener.mock.calls.length).toBe(seedNotifies + 1)
    expect(store.getSnapshot().book?.lastSequence).toBe(3)
    expect(store.getSnapshot().trades.map((t) => t.id)).toEqual(['c', 'b', 'a'])
    store.destroy()
  })

  it('freezes the book on a sequence gap and flags needsResync', async () => {
    const store = new ExchangeFeedStore()
    store.seed({ depth: depth(10) })

    store.pushDepth(depth(12)) // missed sequence 11
    await flushFrames()

    const snapshot = store.getSnapshot()
    expect(snapshot.needsResync).toBe(true)
    expect(snapshot.book?.lastSequence).toBe(10) // last good book held

    // REST resync seed clears the flag and resumes the stream.
    store.seed({ depth: depth(50) })
    store.pushDepth(depth(51))
    await flushFrames()

    const recovered = store.getSnapshot()
    expect(recovered.needsResync).toBe(false)
    expect(recovered.book?.lastSequence).toBe(51)
    store.destroy()
  })

  it('ignores gap detection before the first snapshot', async () => {
    const store = new ExchangeFeedStore()
    store.pushDepth(depth(7)) // no prior book → never a gap
    await flushFrames()
    expect(store.getSnapshot().book?.lastSequence).toBe(7)
    expect(store.getSnapshot().needsResync).toBe(false)
    store.destroy()
  })

  it('dedupes trades by id and keeps the newest-first, capped list', async () => {
    const store = new ExchangeFeedStore()
    const many = Array.from({ length: 550 }, (_, i) => trade(`id${i}`, '1', (i + 1) * 100))
    store.seed({ trades: many })
    expect(store.getSnapshot().trades).toHaveLength(500)
    expect(store.getSnapshot().trades[0]!.id).toBe('id549')

    store.pushTrade(trade('id549', '1', 54_900)) // duplicate id — dropped
    store.pushTrade(trade('new', '2', 100_000))
    await flushFrames()
    expect(store.getSnapshot().trades[0]!.id).toBe('new')
    expect(store.getSnapshot().trades).toHaveLength(500)
    store.destroy()
  })

  it('orders ISO-string timestamps newest-first regardless of arrival order', async () => {
    const store = new ExchangeFeedStore()
    store.seed({ trades: [trade('later', '1', 5_000)] })
    store.pushTrade(trade('earlier', '1', 1_000))
    store.pushTrade(trade('latest', '1', 9_000))
    await flushFrames()
    expect(store.getSnapshot().trades.map((t) => t.id)).toEqual(['latest', 'later', 'earlier'])
    store.destroy()
  })

  it('reset clears everything for a pair switch', () => {
    const store = new ExchangeFeedStore()
    store.seed({ depth: depth(1), trades: [trade('a', '1', 0)] })
    store.reset()
    const snapshot = store.getSnapshot()
    expect(snapshot.book).toBeNull()
    expect(snapshot.trades).toEqual([])
    expect(snapshot.needsResync).toBe(false)
    store.destroy()
  })
})
