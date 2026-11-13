import { HubConnectionState } from '@microsoft/signalr'
import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useState, useSyncExternalStore } from 'react'

import type { Ticker } from '@/lib/api/types'
import { createHubConnection } from '@/lib/signalr'

import { applyTickers } from '../api/apply-tickers'

export type HubStatus = 'connecting' | 'live' | 'reconnecting' | 'offline'

/**
 * Module-level mirror of the hub status, published by the single connection the
 * root layout owns. Surfaces like the home hero read it through `useHubStatus`
 * without ever opening a second SignalR connection.
 */
let publishedStatus: HubStatus = 'connecting'
const statusListeners = new Set<() => void>()

function publishStatus(status: HubStatus) {
  if (publishedStatus === status) return
  publishedStatus = status
  statusListeners.forEach((notify) => notify())
}

/** Reads the market hub status opened once by the root layout (no new connection). */
export function useHubStatus(): HubStatus {
  return useSyncExternalStore(
    (notify) => {
      statusListeners.add(notify)
      return () => statusListeners.delete(notify)
    },
    () => publishedStatus,
    () => publishedStatus,
  )
}

/**
 * Connects to the market hub for the lifetime of the calling component (mount once, in the root
 * layout) and merges `TickerUpdated` batches into the TanStack Query cache.
 */
export function useMarketHub(): HubStatus {
  const queryClient = useQueryClient()
  const [status, setStatus] = useState<HubStatus>('connecting')

  useEffect(() => {
    const connection = createHubConnection('/hubs/market')
    let disposed = false

    const update = (next: HubStatus) => {
      if (disposed) return
      setStatus(next)
      publishStatus(next)
    }

    connection.on('TickerUpdated', (tickers: Ticker[]) => applyTickers(queryClient, tickers))
    connection.onreconnecting(() => update('reconnecting'))
    connection.onreconnected(() => update('live'))
    connection.onclose(() => update('offline'))

    connection
      .start()
      .then(() => update('live'))
      .catch(() => update('offline'))

    return () => {
      disposed = true
      if (connection.state !== HubConnectionState.Disconnected) void connection.stop()
    }
  }, [queryClient])

  return status
}
