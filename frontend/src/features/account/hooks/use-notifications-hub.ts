import { HubConnectionState } from '@microsoft/signalr'
import { useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'

import { getAccessToken } from '@/features/auth/hooks/use-auth'
import type { AppNotification } from '@/lib/api/types'
import { createHubConnection } from '@/lib/signalr'

import { accountKeys } from '../api/account-api'

/**
 * Owns the authenticated `/hubs/notifications` connection for the lifetime of the caller
 * (mount once, in the root layout) while the user is signed in. The server pushes:
 *  - `NotificationReceived(notification)` — a fresh in-app notification
 *  - `UnreadCountChanged(count)` — the new unread total
 * The bearer token is supplied per request via `accessTokenFactory` so silent refreshes are
 * always picked up; on auth loss the hub is torn down and re-created on the next login.
 */
export function useNotificationsHub(isAuthenticated: boolean) {
  const queryClient = useQueryClient()

  useEffect(() => {
    if (!isAuthenticated) return
    const connection = createHubConnection('/hubs/notifications', {
      accessTokenFactory: () => getAccessToken() ?? '',
    })
    let disposed = false

    connection.on('NotificationReceived', (_notification: AppNotification) => {
      // The list refetch below carries the notification; the count arrives separately.
      void queryClient.invalidateQueries({ queryKey: accountKeys.notifications.all() })
    })
    connection.on('UnreadCountChanged', (unreadCount: number) => {
      queryClient.setQueryData(accountKeys.notifications.unreadCount(), { count: unreadCount })
    })

    connection.start().catch(() => {
      // Negotiate may race the silent session restore — retry once a token exists.
      if (!disposed && getAccessToken()) connection.start().catch(() => undefined)
    })

    return () => {
      disposed = true
      if (connection.state !== HubConnectionState.Disconnected) void connection.stop()
    }
  }, [isAuthenticated, queryClient])
}
