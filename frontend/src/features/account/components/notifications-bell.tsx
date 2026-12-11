import { Link } from '@tanstack/react-router'
import {
  Bell,
  CandlestickChart,
  CheckCheck,
  Megaphone,
  ShieldCheck,
  UserRound,
  type LucideIcon,
} from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { useAuth } from '@/features/auth/hooks/use-auth'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import { formatRelative, useNowTicker } from '../lib/relative-time'
import {
  useMarkAllNotificationsRead,
  useNotifications,
  useUnreadNotificationsCount,
} from '../hooks/use-notifications'

const LATEST_COUNT = 5

const CATEGORY_ICON: Record<string, LucideIcon> = {
  Security: ShieldCheck,
  Account: UserRound,
  Trading: CandlestickChart,
  Marketing: Megaphone,
}

/** Header bell: unread badge + dropdown with the latest notifications and a "view all" link. */
export function NotificationsBell() {
  const { t } = useTranslation()
  const { isAuthenticated } = useAuth()
  const { dateTime } = useFormat()
  const unread = useUnreadNotificationsCount(isAuthenticated)
  const latest = useNotifications(1, true, isAuthenticated)
  const markAll = useMarkAllNotificationsRead()
  const now = useNowTicker(isAuthenticated)

  if (!isAuthenticated) return null

  const count = unread.data?.count ?? 0

  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button
          variant="ghost"
          size="icon"
          aria-label={t('account.notifications.bellLabel', { count })}
          className="relative"
        >
          <Bell aria-hidden className="size-4" />
          {count > 0 && (
            <span
              aria-hidden
              className="absolute top-0.5 right-0.5 flex h-4 min-w-4 items-center justify-center rounded-full bg-down px-1 text-[10px] leading-none font-semibold text-white ring-2 ring-background tabular-nums"
            >
              {count > 99 ? '99+' : count}
            </span>
          )}
        </Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end" className="w-80">
        <DropdownMenuLabel className="flex items-center justify-between gap-2">
          <span>{t('account.notifications.bellHeading')}</span>
          <button
            type="button"
            className="inline-flex items-center gap-1 rounded text-xs text-muted-foreground transition-colors hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none disabled:opacity-50"
            disabled={markAll.isPending || count === 0}
            onClick={() =>
              markAll.mutate(undefined, {
                onSuccess: () => toast.success(t('account.notifications.markedAllToast')),
              })
            }
          >
            <CheckCheck aria-hidden className="size-3.5" />
            {t('account.notifications.markAllRead')}
          </button>
        </DropdownMenuLabel>
        <DropdownMenuSeparator />
        {latest.data && latest.data.items.length > 0 ? (
          latest.data.items.slice(0, LATEST_COUNT).map((notification) => {
            const isUnread = notification.readAt === null
            const CategoryIcon = CATEGORY_ICON[notification.category] ?? Bell
            const relative = formatRelative(notification.createdAt, now, t)
            return (
              <div
                key={notification.id}
                className={cn(
                  'flex items-start gap-2.5 px-2 py-2',
                  isUnread && 'bg-primary/[0.06]',
                )}
                title={notification.body}
              >
                <span
                  aria-hidden
                  className={cn(
                    'mt-0.5 flex size-7 shrink-0 items-center justify-center rounded-full',
                    isUnread ? 'bg-primary/15 text-primary' : 'bg-muted text-muted-foreground',
                  )}
                >
                  <CategoryIcon className="size-3.5" />
                </span>
                <div className="flex min-w-0 flex-col gap-0.5">
                  <span
                    className={cn(
                      'flex items-center gap-1.5 truncate text-sm',
                      isUnread ? 'font-semibold' : 'text-muted-foreground',
                    )}
                  >
                    {notification.title}
                  </span>
                  <span className="truncate text-xs text-muted-foreground">
                    {notification.body}
                  </span>
                  <span
                    className="text-xs text-muted-foreground tabular-nums"
                    title={dateTime(notification.createdAt)}
                  >
                    {relative || dateTime(notification.createdAt)}
                  </span>
                </div>
              </div>
            )
          })
        ) : (
          <p className="px-2 py-6 text-center text-sm text-muted-foreground">
            {t('account.notifications.bellEmpty')}
          </p>
        )}
        <DropdownMenuSeparator />
        <div className="p-1">
          <Link
            to="/account/notifications"
            className="block rounded-lg px-2 py-1.5 text-center text-sm text-link transition-colors hover:underline focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
          >
            {t('account.notifications.viewAll')}
          </Link>
        </div>
      </DropdownMenuContent>
    </DropdownMenu>
  )
}
