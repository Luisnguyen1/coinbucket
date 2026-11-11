import { BellOff, CheckCheck } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import type { NotificationCategory } from '@/lib/api/types'
import { useFormat } from '@/lib/format'

import {
  NOTIFICATIONS_PAGE_SIZE,
  useMarkAllNotificationsRead,
  useMarkNotificationRead,
  useNotifications,
  useUnreadNotificationsCount,
} from '../hooks/use-notifications'

const CATEGORY_KEY = {
  Security: 'account.notifications.category.security',
  Account: 'account.notifications.category.account',
  Trading: 'account.notifications.category.trading',
  Marketing: 'account.notifications.category.marketing',
} as const satisfies Record<NotificationCategory, string>

/** In-app notification feed: unread first, mark one/all read, paged. */
export function NotificationsList() {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const [page, setPage] = useState(1)
  const notifications = useNotifications(page)
  const unread = useUnreadNotificationsCount()
  const markRead = useMarkNotificationRead()
  const markAll = useMarkAllNotificationsRead()

  const totalPages = Math.max(
    1,
    Math.ceil((notifications.data?.totalCount ?? 0) / NOTIFICATIONS_PAGE_SIZE),
  )
  const unreadCount = unread.data?.count ?? 0

  return (
    <Card>
      <CardHeader className="flex-row flex-wrap items-start justify-between gap-3">
        <div className="flex flex-col gap-1.5">
          <CardTitle>{t('account.notifications.title')}</CardTitle>
          <CardDescription>{t('account.notifications.description')}</CardDescription>
        </div>
        <Button
          variant="outline"
          size="sm"
          disabled={markAll.isPending || unreadCount === 0}
          onClick={() =>
            markAll.mutate(undefined, {
              onSuccess: () => toast.success(t('account.notifications.markedAllToast')),
            })
          }
        >
          <CheckCheck aria-hidden className="size-4" />
          {markAll.isPending ? t('account.common.working') : t('account.notifications.markAllRead')}
        </Button>
      </CardHeader>
      <CardContent className="flex flex-col gap-3">
        {notifications.isError ? (
          <p className="py-6 text-center text-sm text-destructive">
            {t('account.common.loadError', { message: notifications.error.message })}
          </p>
        ) : !notifications.data ? (
          <div className="flex flex-col gap-2">
            {[0, 1, 2].map((i) => (
              <Skeleton key={i} className="h-14 w-full" />
            ))}
          </div>
        ) : notifications.data.items.length === 0 ? (
          <div className="flex flex-col items-center gap-3 py-10 text-center">
            <span
              aria-hidden
              className="flex size-11 items-center justify-center rounded-full bg-muted"
            >
              <BellOff className="size-5 text-muted-foreground" />
            </span>
            <p className="max-w-sm text-sm leading-relaxed text-muted-foreground">
              {t('account.notifications.empty')}
            </p>
          </div>
        ) : (
          <>
            <ul className="flex flex-col">
              {notifications.data.items.map((notification) => {
                const isUnread = notification.readAt === null
                return (
                  <li
                    key={notification.id}
                    className={
                      'flex items-start justify-between gap-4 border-b px-1 py-3 last:border-b-0 ' +
                      (isUnread ? 'bg-primary/5' : '')
                    }
                  >
                    <div className="flex min-w-0 items-start gap-3">
                      <span
                        aria-hidden
                        className={
                          'mt-1.5 size-2 shrink-0 rounded-full ' +
                          (isUnread ? 'bg-primary' : 'bg-transparent')
                        }
                      />
                      <div className="flex min-w-0 flex-col gap-1">
                        <div className="flex flex-wrap items-center gap-2">
                          <span className={'text-sm ' + (isUnread ? 'font-medium' : '')}>
                            {notification.title}
                          </span>
                          <Badge variant="secondary">
                            {t(CATEGORY_KEY[notification.category])}
                          </Badge>
                        </div>
                        <p className="text-sm text-muted-foreground">{notification.body}</p>
                        <span className="text-xs text-muted-foreground">
                          {dateTime(notification.createdAt)}
                        </span>
                      </div>
                    </div>
                    {isUnread && (
                      <Button
                        variant="ghost"
                        size="sm"
                        className="shrink-0"
                        disabled={markRead.isPending && markRead.variables === notification.id}
                        onClick={() => markRead.mutate(notification.id)}
                      >
                        {markRead.isPending && markRead.variables === notification.id
                          ? t('account.common.working')
                          : t('account.notifications.markRead')}
                      </Button>
                    )}
                  </li>
                )
              })}
            </ul>
            <div className="flex items-center justify-between gap-4 text-sm text-muted-foreground">
              <span className="tabular-nums">
                {t('account.common.pageOf', { page, total: totalPages })}
              </span>
              <div className="flex items-center gap-2">
                <Button
                  variant="outline"
                  size="sm"
                  disabled={page <= 1 || notifications.isFetching}
                  onClick={() => setPage((p) => Math.max(1, p - 1))}
                >
                  {t('account.common.prevPage')}
                </Button>
                <Button
                  variant="outline"
                  size="sm"
                  disabled={page >= totalPages || notifications.isFetching}
                  onClick={() => setPage((p) => p + 1)}
                >
                  {t('account.common.nextPage')}
                </Button>
              </div>
            </div>
          </>
        )}
      </CardContent>
    </Card>
  )
}
