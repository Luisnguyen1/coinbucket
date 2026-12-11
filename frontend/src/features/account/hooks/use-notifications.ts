import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import type { NotificationPreferenceItem } from '@/lib/api/types'

import { accountKeys, notificationsApi } from '../api/account-api'

export const NOTIFICATIONS_PAGE_SIZE = 10

export function useNotifications(page: number, unreadFirst = true, enabled = true) {
  return useQuery({
    queryKey: accountKeys.notifications.list(page, NOTIFICATIONS_PAGE_SIZE, unreadFirst),
    queryFn: () => notificationsApi.list(page, NOTIFICATIONS_PAGE_SIZE, unreadFirst),
    placeholderData: keepPreviousData,
    enabled,
  })
}

export function useUnreadNotificationsCount(enabled = true) {
  return useQuery({
    queryKey: accountKeys.notifications.unreadCount(),
    queryFn: () => notificationsApi.unreadCount(),
    enabled,
  })
}

export function useMarkNotificationRead() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => notificationsApi.markRead(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: accountKeys.notifications.all() })
    },
  })
}

export function useMarkAllNotificationsRead() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => notificationsApi.markAllRead(),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: accountKeys.notifications.all() })
    },
  })
}

export function useNotificationPreferences() {
  return useQuery({
    queryKey: accountKeys.notifications.preferences(),
    queryFn: () => notificationsApi.preferences(),
  })
}

/** Sends the full matrix (the API replaces all items); the cache is set from the response. */
export function useUpdateNotificationPreferences() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (items: NotificationPreferenceItem[]) => notificationsApi.updatePreferences(items),
    onSuccess: (preferences) =>
      queryClient.setQueryData(accountKeys.notifications.preferences(), preferences),
  })
}
