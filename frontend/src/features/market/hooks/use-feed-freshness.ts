import { useQuery } from '@tanstack/react-query'
import { useEffect, useState } from 'react'

import { marketQueries } from '../api/market-api'
import { useMarketFeedStore } from '../store'
import type { HubStatus } from './use-market-hub'

/** How often staleness is re-evaluated, independent of incoming ticks. */
const RECHECK_MS = 5_000
/** Data is stale once no tick arrived for this many sync intervals. */
const STALE_INTERVALS = 2

/** Hub status plus `stale`: connected, but no fresh data for too long. */
export type FeedStatus = HubStatus | 'stale'

export function useFeedFreshness(): {
  status: FeedStatus
  isStale: boolean
  /** Epoch ms of the last tick, or of the server's last sync when no tick arrived yet. */
  lastUpdatedAt: number | null
  /** Clock the staleness was evaluated against (refreshed every 5 s). */
  now: number
} {
  const hubStatus = useMarketFeedStore((state) => state.hubStatus)
  const lastTickAt = useMarketFeedStore((state) => state.lastTickAt)
  const { data: feed } = useQuery(marketQueries.feedStatus())
  const [now, setNow] = useState(() => Date.now())

  useEffect(() => {
    const id = setInterval(() => setNow(Date.now()), RECHECK_MS)
    return () => clearInterval(id)
  }, [])

  const lastSyncAt = feed?.lastSyncAt ? Date.parse(feed.lastSyncAt) : Number.NaN
  const lastUpdatedAt = lastTickAt ?? (Number.isFinite(lastSyncAt) ? lastSyncAt : null)
  const isStale =
    lastUpdatedAt !== null &&
    feed !== undefined &&
    now - lastUpdatedAt > STALE_INTERVALS * feed.syncIntervalSeconds * 1000

  // Offline / reconnecting already say more than "delayed"; stale only refines a live connection.
  const status: FeedStatus = hubStatus === 'live' && isStale ? 'stale' : hubStatus

  return { status, isStale, lastUpdatedAt, now }
}