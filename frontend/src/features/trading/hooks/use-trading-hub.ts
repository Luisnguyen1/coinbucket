import { HubConnectionState, type HubConnection } from '@microsoft/signalr'
import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState, useSyncExternalStore } from 'react'

import { getAccessToken } from '@/features/auth/hooks/use-auth'
import { createHubConnection } from '@/lib/signalr'

import { tradingApi, tradingKeys, type DepthLevel } from '../api/trading-api'
import type {
  BalancesChanged,
  DepthUpdated,
  MyTradeExecuted,
  OrderUpdated,
  PairTicker,
  PublicTrade,
  TickerUpdated,
  TradesUpdated,
} from '../api/types'
import { ExchangeFeedStore, type FeedSnapshot } from '../lib/feed-store'

export type HubStatus = 'connecting' | 'live' | 'reconnecting' | 'offline'

export type TradingHubResult = {
  status: HubStatus
  /** Throttled live snapshot (book + trades + last trade + resync flag). */
  feed: FeedSnapshot
}

/**
 * Owns the `/hubs/exchange` connection for the trading terminal.
 *
 * - Subscribes to ONE pair (the active route). Switching pairs unsubscribes the
 *   old pair, resets the feed store and re-seeds from REST.
 * - Depth: full top-N snapshots land in `ExchangeFeedStore`; a sequence gap
 *   (> +1 ahead of the last applied snapshot) freezes the book and triggers a
 *   REST resync at the UI depth level.
 * - Trades: appended through the same store — one flush per animation frame,
 *   never per message.
 * - Ticker: patched straight into the query cache (per-pair seed query and the
 *   all-pairs map the pair selector reads).
 * - User events (OrderUpdated / MyTradeExecuted / BalancesChanged) invalidate
 *   the trading queries. They only arrive while authenticated, so the
 *   connection carries an accessTokenFactory in that case and is rebuilt when
 *   the auth mode changes (the token itself is read fresh per request).
 */
export function useTradingHub(pair: string, depthLevel: DepthLevel): TradingHubResult {
  const queryClient = useQueryClient()
  const [status, setStatus] = useState<HubStatus>('connecting')

  // The store outlives renders; one instance per mounted terminal.
  const [store] = useState(() => new ExchangeFeedStore())

  const connectionRef = useRef<HubConnection | null>(null)
  const resyncTimerRef = useRef<ReturnType<typeof setTimeout> | null>(null)

  // Latest values the connection callbacks must see without reconnecting.
  // Synced in effects (never during render) — hub messages are async, so the
  // commit has landed before any callback reads them.
  const pairRef = useRef(pair)
  const levelRef = useRef(depthLevel)
  useEffect(() => {
    pairRef.current = pair
  }, [pair])
  useEffect(() => {
    levelRef.current = depthLevel
  }, [depthLevel])

  const feed = useSyncExternalStore(store.subscribe, store.getSnapshot)

  const scheduleResync = () => {
    if (resyncTimerRef.current !== null) return // one in-flight resync at a time
    resyncTimerRef.current = setTimeout(() => {
      resyncTimerRef.current = null
      void tradingApi
        .depth(pairRef.current, levelRef.current)
        .then((depth) => store.seed({ depth }))
        .catch(() => store.seed({ depth: null })) // next contiguous snapshot re-seeds anyway
    }, 50)
  }

  // (Re)connect when the auth mode (token-bearing vs anonymous) changes.
  const tokenPresent = getAccessToken() !== null
  useEffect(() => {
    const connection = createHubConnection('/hubs/exchange', {
      accessTokenFactory: () => getAccessToken() ?? '',
    })
    connectionRef.current = connection
    let disposed = false

    connection.on('DepthUpdated', (update: DepthUpdated) => {
      if (update.pair !== pairRef.current) return
      store.pushDepth({
        pair: update.pair,
        lastSequence: update.lastSequence,
        bids: update.bids,
        asks: update.asks,
      })
      if (store.pendingDepthHasGap()) scheduleResync()
    })
    connection.on('TradesUpdated', (update: TradesUpdated) => {
      if (update.pair !== pairRef.current) return
      store.pushTrade(update.trade)
    })
    connection.on('TickerUpdated', (update: TickerUpdated) => {
      // The push stats lack the `pair` field the REST TickerDto carries; rebuild
      // the full DTO so hub patches and REST seeds share one cache shape.
      const ticker: PairTicker = { pair: update.pair, ...update.stats }
      queryClient.setQueryData(tradingKeys.ticker(update.pair), ticker)
      queryClient.setQueryData<Record<string, PairTicker>>(tradingKeys.tickers(), (current) =>
        current ? { ...current, [update.pair]: ticker } : current,
      )
    })
    connection.on('OrderUpdated', (_update: OrderUpdated) => {
      void queryClient.invalidateQueries({ queryKey: tradingKeys.orders.all() })
    })
    connection.on('MyTradeExecuted', (_update: MyTradeExecuted) => {
      void queryClient.invalidateQueries({ queryKey: tradingKeys.tradeHistoryAll() })
      void queryClient.invalidateQueries({ queryKey: tradingKeys.assets() })
    })
    connection.on('BalancesChanged', (_update: BalancesChanged) => {
      void queryClient.invalidateQueries({ queryKey: tradingKeys.assets() })
    })

    connection.onreconnecting(() => setStatus('reconnecting'))
    connection.onreconnected(() => {
      setStatus('live')
      // The socket (and its server-side subscriptions) was lost: resubscribe and
      // re-seed from REST so sequence numbers continue from a fresh snapshot.
      void connection.invoke('Subscribe', pairRef.current).catch(() => undefined)
      seedFromRest(store, pairRef.current, levelRef.current)
    })
    connection.onclose(() => {
      if (!disposed) setStatus('offline')
    })

    // Reset to "connecting" without a synchronous setState in the effect body.
    queueMicrotask(() => {
      if (!disposed) setStatus('connecting')
    })
    connection
      .start()
      .then(() => {
        if (disposed) return
        setStatus('live')
        void connection.invoke('Subscribe', pairRef.current).catch(() => undefined)
      })
      .catch(() => {
        if (!disposed) setStatus('offline')
      })

    return () => {
      disposed = true
      connectionRef.current = null
      if (resyncTimerRef.current !== null) clearTimeout(resyncTimerRef.current)
      resyncTimerRef.current = null
      if (connection.state !== HubConnectionState.Disconnected) void connection.stop()
    }
    // Re-runs only when the auth mode flips; pair/level changes are handled below.
    // eslint-disable-next-line react-hooks/exhaustive-deps -- scheduleResync is a stable-behavior closure over refs; adding it would reconnect every render
  }, [tokenPresent, queryClient, store])

  // Pair or depth-level change: swap the hub subscription and reseed the feed.
  useEffect(() => {
    const connection = connectionRef.current
    if (connection && connection.state === HubConnectionState.Connected) {
      void connection.invoke('Subscribe', pair).catch(() => undefined)
      // The previous pair is unsubscribed on the NEXT run's cleanup so the mount
      // pass (which the initial Subscribe in the connect effect covers) skips it.
    }
    store.reset()
    seedFromRest(store, pair, depthLevel)
  }, [pair, depthLevel, store])

  // Unsubscribe the previous pair after the new one is subscribed (cleanup form
  // of the effect above, kept separate to observe the actual previous value).
  useEffect(() => {
    const previous = pair
    return () => {
      const connection = connectionRef.current
      if (connection && connection.state === HubConnectionState.Connected) {
        void connection.invoke('Unsubscribe', previous).catch(() => undefined)
      }
    }
  }, [pair])

  return { status, feed }
}

/** REST seed for the feed store (depth + recent trades). */
function seedFromRest(store: ExchangeFeedStore, pair: string, level: DepthLevel): void {
  void tradingApi.depth(pair, level).then(
    (depth) => store.seed({ depth }),
    () => undefined,
  )
  void tradingApi.trades(pair).then(
    (trades: PublicTrade[]) => store.seed({ trades }),
    () => undefined,
  )
}
