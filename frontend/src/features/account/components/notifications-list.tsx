import { BellOff, CandlestickChart, CheckCheck, Megaphone, ShieldCheck, UserRound, type LucideIcon } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Button } from '@/components/ui/button'
import { Badge } from '@/components/ui/badge'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import type { NotificationCategory } from '@/lib/api/types'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import { formatRelative, useNowTicker } from '../lib/relative-time'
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

const CATEGORY_ICON: Record<NotificationCategory, LucideIcon> = {
  Security: ShieldCheck,
  Account: UserRound,
  Trading: CandlestickChart,
  Marketing: Megaphone,
}

/** In-app notification feed: unread first with tinted rows and type glyphs, mark one/all read, paged. */
export function NotificationsList() {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const [page, setPage] = useState(1)
  const notifications = useNotifications(page)
  const unread = useUnreadNotificationsCount()
  const markRead = useMarkNotificationRead()
  const markAll = useMarkAllNotificationsRead()
  const now = useNowTicker(notifications.data != null)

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
                const CategoryIcon = CATEGORY_ICON[notification.category]
                const relative = formatRelative(notification.createdAt, now, t)
                return (
                  <li
                    key={notification.id}
                    className={cn(
                      '-mx-3 flex items-start justify-between gap-4 rounded-lg border-b px-3 py-3 transition-colors last:border-b-0',
                      isUnread ? 'bg-primary/[0.06]' : 'hover:bg-accent/40',
                    )}
                  >
                    <div className="flex min-w-0 items-start gap-3">
                      <span
                        aria-hidden
                        className={cn(
                          'mt-0.5 flex size-8 shrink-0 items-center justify-center rounded-full',
                          isUnread
                            ? 'bg-primary/15 text-primary'
                            : 'bg-muted text-muted-foreground',
                        )}
                      >
                        <CategoryIcon className="size-4" />
                      </span>
                      <div className="flex min-w-0 flex-col gap-1">
                        <div className="flex flex-wrap items-center gap-2">
                          <span
                            className={
                              'text-sm ' +
                              (isUnread ? 'font-semibold' : 'text-muted-foreground')
                            }
                          >
                            {notification.title}
                          </span>
                          <Badge variant={isUnread ? 'secondary' : 'outline'}>
                            {t(CATEGORY_KEY[notification.category])}
                          </Badge>
                        </div>
                        <p className="text-sm text-muted-foreground">{notification.body}</p>
                        <span
                          className="text-xs text-muted-foreground tabular-nums"
                          title={dateTime(notification.createdAt)}
                        >
                          {relative || dateTime(notification.createdAt)}
                        </span>
                      </div>
                    </div>
                    <div className="flex shrink-0 items-start gap-2 pt-1">
                      {isUnread && (
                        <span aria-hidden className="mt-1.5 size-2 rounded-full bg-primary" />
                      )}
                      {isUnread && (
                        <Button
                          variant="ghost"
                          size="sm"
                          disabled={markRead.isPending && markRead.variables === notification.id}
                          onClick={() => markRead.mutate(notification.id)}
                        >
                          {markRead.isPending && markRead.variables === notification.id
                            ? t('account.common.working')
                            : t('account.notifications.markRead')}
                        </Button>
                      )}
                    </div>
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
