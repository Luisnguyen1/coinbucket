import { useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'

import { useAuth } from '@/features/auth/hooks/use-auth'

import { useNotificationsHub } from '../hooks/use-notifications-hub'

/**
 * Renders nothing; owns the /hubs/notifications connection for the whole app while signed in.
 * Mounted once in the root layout so the header bell stays live on every page.
 */
export function NotificationsBridge() {
  const { isAuthenticated } = useAuth()
  const queryClient = useQueryClient()
  useNotificationsHub(isAuthenticated)

  // When the session ends, drop cached notifications and the unread badge.
  useEffect(() => {
    if (!isAuthenticated) {
      queryClient.removeQueries({ queryKey: ['account', 'notifications'] })
    }
  }, [isAuthenticated, queryClient])

  return null
}
