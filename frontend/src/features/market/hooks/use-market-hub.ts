import { type HubConnection, HubConnectionState } from '@microsoft/signalr'
import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'

import type { Ticker } from '@/lib/api/types'
import { createHubConnection } from '@/lib/signalr'

import { applyTickers } from '../api/apply-tickers'
import { useMarketFeedStore } from '../store'
import type { MarketHubApi } from './market-hub-context.tsx'

export type HubStatus = 'connecting' | 'live' | 'reconnecting' | 'offline'

/**
 * Reads the market hub status published by the single connection the root layout owns
 * (no second SignalR connection). The state itself lives in `useMarketFeedStore`.
 */
export function useHubStatus(): HubStatus {
  return useMarketFeedStore((state) => state.hubStatus)
}

/** Set by the mounted `useMarketHub`; lets any component retry a dead connection. */
let reconnectActive: (() => void) | null = null

/** Restarts the market hub when it is fully disconnected (no-op while connecting/reconnecting). */
export function reconnectMarketHub() {
  reconnectActive?.()
}

/** Newest ticker timestamp (epoch ms) of a batch; falls back to now if none can be parsed. */
function latestTimestamp(tickers: Ticker[]): number | null {
  if (tickers.length === 0) return null
  let latest = Number.NEGATIVE_INFINITY
  for (const ticker of tickers) {
    const ms = Date.parse(ticker.timestamp)
    if (Number.isFinite(ms) && ms > latest) latest = ms
  }
  return Number.isFinite(latest) ? latest : Date.now()
}

// ---------------------------------------------------------------------------
// Ticker subscription manager (RT-002-FE)
// ---------------------------------------------------------------------------

/** Changes made within this window are merged into one Subscribe/Unsubscribe round trip. */
const FLUSH_DELAY_MS = 100
/** Server limit per call (RT-002-BE). */
const MAX_SLUGS_PER_CALL = 50
/** Same shape the server validates: lowercase slug, 1-100 chars. */
const SLUG_PATTERN = /^[a-z0-9-]{1,100}$/

type SubscribeTickersResult = { accepted: string[]; rejected: string[] }

type TickerSubscriptionManager = MarketHubApi & {
  /** Binds the manager to a live connection; the returned function unbinds it. */
  attach: (connection: HubConnection) => () => void
  /** Re-sends every active subscription, then pulls a snapshot to fill the gap. */
  resync: () => void
}

function chunk<T>(items: T[], size: number): T[][] {
  const batches: T[][] = []
  for (let i = 0; i < items.length; i += size) batches.push(items.slice(i, i + size))
  return batches
}

/** SignalR surfaces an unknown hub method as an error mentioning the missing method. */
function isMissingMethodError(error: unknown): boolean {
  const message = error instanceof Error ? error.message : String(error)
  return /method does not exist|method not found|unknown method/i.test(message)
}

function warn(message: string, detail?: unknown) {
  if (import.meta.env.DEV) console.warn(`[market-hub] ${message}`, detail)
}

function createTickerSubscriptionManager(
  onSnapshot: (tickers: Ticker[]) => void,
): TickerSubscriptionManager {
  /** slug -> number of components currently interested. */
  const refCounts = new Map<string, number>()
  /** What the server believes this connection is subscribed to. */
  const remote = new Set<string>()
  let connection: HubConnection | null = null
  let timer: ReturnType<typeof setTimeout> | undefined
  /** Serialises network work so calls reach the server in the order they were decided. */
  let queue: Promise<void> = Promise.resolve()
  /** True once the backend turned out not to support manual subscriptions (old backend). */
  let legacy = false

  const activeSlugs = () => [...refCounts.keys()]

  function enqueue(task: () => Promise<void>) {
    queue = queue.then(task).catch(() => undefined)
  }

  function scheduleFlush() {
    if (timer !== undefined) return
    timer = setTimeout(() => {
      timer = undefined
      enqueue(sync)
    }, FLUSH_DELAY_MS)
  }

  /** Old backend: no Subscribe* methods, but it broadcasts everything anyway. */
  async function fallbackToLegacy(conn: HubConnection) {
    legacy = true
    remote.clear()
    try {
      await conn.invoke('SubscribeAllTickers')
    } catch {
      // Backend predates groups entirely and already sends every batch; nothing to do.
    }
  }

  /** Diffs desired vs. remote subscriptions and sends only the difference. */
  async function sync() {
    const conn = connection
    if (!conn || legacy || conn.state !== HubConnectionState.Connected) return

    const desired = new Set(activeSlugs())
    const toAdd = [...desired].filter((slug) => !remote.has(slug))
    const toRemove = [...remote].filter((slug) => !desired.has(slug))
    if (toAdd.length === 0 && toRemove.length === 0) return

    // Optimistic: reflect the intent now so overlapping flushes never double-send.
    toAdd.forEach((slug) => remote.add(slug))
    toRemove.forEach((slug) => remote.delete(slug))

    try {
      // Subscribe first so a page change never leaves a gap in live data.
      for (const batch of chunk(toAdd, MAX_SLUGS_PER_CALL)) {
        const result = await conn.invoke<SubscribeTickersResult | undefined>('SubscribeTickers', batch)
        if (result?.rejected?.length) warn('slugs rejected by server', result.rejected)
      }
      for (const batch of chunk(toRemove, MAX_SLUGS_PER_CALL)) {
        await conn.invoke('UnsubscribeTickers', batch)
      }
    } catch (error) {
      if (isMissingMethodError(error)) {
        await fallbackToLegacy(conn)
        return
      }
      // Roll back so the next change (or reconnect) retries what did not go through.
      toAdd.forEach((slug) => remote.delete(slug))
      toRemove.forEach((slug) => remote.add(slug))
      warn('subscribe sync failed', error)
    }
  }

  async function resyncNow() {
    const conn = connection
    if (!conn || conn.state !== HubConnectionState.Connected) return

    legacy = false
    // A new connection id has no group membership: forget what we thought was subscribed.
    remote.clear()
    await sync()
    if (legacy) return

    // Fill whatever was missed while offline / before the subscription took effect.
    try {
      for (const batch of chunk(activeSlugs(), MAX_SLUGS_PER_CALL)) {
        const tickers = await conn.invoke<Ticker[] | undefined>('GetTickerSnapshot', batch)
        if (tickers?.length) onSnapshot(tickers)
      }
    } catch (error) {
      if (!isMissingMethodError(error)) warn('snapshot failed', error)
    }
  }

  return {
    subscribe(slugs) {
      const unique = [
        ...new Set(slugs.map((slug) => slug.trim().toLowerCase()).filter((slug) => SLUG_PATTERN.test(slug))),
      ]
      unique.forEach((slug) => refCounts.set(slug, (refCounts.get(slug) ?? 0) + 1))
      scheduleFlush()

      let released = false
      return () => {
        if (released) return
        released = true
        for (const slug of unique) {
          const next = (refCounts.get(slug) ?? 0) - 1
          if (next > 0) refCounts.set(slug, next)
          else refCounts.delete(slug)
        }
        scheduleFlush()
      }
    },

    attach(conn) {
      connection = conn
      legacy = false
      remote.clear()
      return () => {
        if (connection === conn) connection = null
        remote.clear()
        if (timer !== undefined) {
          clearTimeout(timer)
          timer = undefined
        }
      }
    },

    resync() {
      enqueue(resyncNow)
    },
  }
}

/**
 * Connects to the market hub for the lifetime of the calling component (mount once, in the root
 * layout), merges `TickerUpdated` batches into the TanStack Query cache and publishes the connection
 * status and the time of the last tick to `useMarketFeedStore`.
 *
 * The connection uses `subscribe=manual`: the server only sends tickers for slugs registered
 * through `hub.subscribe` (see `useTickerSubscription`). Provide `hub` to the tree with
 * `<MarketHubContext.Provider value={hub}>`. `reconnect` restarts a fully disconnected hub.
 */
export function useMarketHub(): { hub: MarketHubApi; reconnect: () => void } {
  const queryClient = useQueryClient()
  // Created once per mount so the context value is stable and survives StrictMode re-runs.
  const [manager] = useState(() =>
    createTickerSubscriptionManager((tickers) => applyTickers(queryClient, tickers)),
  )

  useEffect(() => {
    const { setHubStatus, markTick } = useMarketFeedStore.getState()
    const connection = createHubConnection('/hubs/market?subscribe=manual')
    const detach = manager.attach(connection)
    let disposed = false

    const update = (next: HubStatus) => {
      if (!disposed) setHubStatus(next)
    }

    const connect = () => {
      update('connecting')
      connection
        .start()
        .then(() => {
          update('live')
          if (!disposed) manager.resync()
        })
        .catch(() => update('offline'))
    }

    connection.on('TickerUpdated', (tickers: Ticker[]) => {
      applyTickers(queryClient, tickers)
      const latest = latestTimestamp(tickers)
      if (latest !== null) markTick(latest)
    })
    connection.onreconnecting(() => update('reconnecting'))
    connection.onreconnected(() => {
      update('live')
      if (!disposed) manager.resync()
    })
    connection.onclose(() => update('offline'))

    const reconnect = () => {
      if (!disposed && connection.state === HubConnectionState.Disconnected) connect()
    }
    reconnectActive = reconnect
    connect()

    return () => {
      disposed = true
      if (reconnectActive === reconnect) reconnectActive = null
      detach()
      if (connection.state !== HubConnectionState.Disconnected) void connection.stop()
    }
  }, [queryClient, manager])

  return { hub: manager, reconnect: reconnectMarketHub }
}