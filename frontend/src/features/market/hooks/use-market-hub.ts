import { HubConnectionState } from '@microsoft/signalr'
import { useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'

import type { Ticker } from '@/lib/api/types'
import { createHubConnection } from '@/lib/signalr'

import { applyTickers } from '../api/apply-tickers'

export type HubStatus = 'connecting' | 'live' | 'reconnecting' | 'offline'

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

    connection.on('TickerUpdated', (tickers: Ticker[]) => applyTickers(queryClient, tickers))
    connection.onreconnecting(() => setStatus('reconnecting'))
    connection.onreconnected(() => setStatus('live'))
    connection.onclose(() => {
      if (!disposed) setStatus('offline')
    })

    connection
      .start()
      .then(() => {
        if (!disposed) setStatus('live')
      })
      .catch(() => {
        if (!disposed) setStatus('offline')
      })

    return () => {
      disposed = true
      if (connection.state !== HubConnectionState.Disconnected) void connection.stop()
    }
  }, [queryClient])

  return status
}
