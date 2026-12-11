import { TriangleAlert } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { buttonVariants } from '@/components/ui/button'
import { useFeedFreshness } from '@/features/market/hooks/use-feed-freshness'
import { reconnectMarketHub } from '@/features/market/hooks/use-market-hub'
import { cn } from '@/lib/utils'

/** Offline this long before the manual "Reconnect" button appears. */
const RECONNECT_AFTER_MS = 30_000

const timeFormat = new Intl.DateTimeFormat('en-GB', {
  hour: '2-digit',
  minute: '2-digit',
  second: '2-digit',
  hour12: false,
})

/** Warns that prices may be outdated (stale feed or offline hub); renders nothing otherwise. */
export function StaleBadge({ className }: { className?: string }) {
  const { t } = useTranslation()
  const { status, isStale, lastUpdatedAt } = useFeedFreshness()
  const offline = status === 'offline'
  const [canReconnect, setCanReconnect] = useState(false)

  useEffect(() => {
    if (!offline) return
    const id = setTimeout(() => setCanReconnect(true), RECONNECT_AFTER_MS)
    return () => {
      clearTimeout(id)
      setCanReconnect(false)
    }
  }, [offline])

  if (!isStale && !offline) return null

  const message =
    lastUpdatedAt === null
      ? t('market.stale.message', { defaultValue: 'Dữ liệu có thể đã cũ' })
      : t('market.stale.messageWithTime', {
          time: timeFormat.format(lastUpdatedAt),
          defaultValue: 'Dữ liệu có thể đã cũ — cập nhật lần cuối {{time}}',
        })

  return (
    <div role="status" className={cn('flex flex-wrap items-center gap-2', className)}>
      <Badge
        variant="outline"
        className="gap-1.5 border-orange-500/40 text-orange-600 dark:text-orange-400"
      >
        <TriangleAlert aria-hidden className="size-3" />
        {message}
      </Badge>
      {canReconnect && (
        <button
          type="button"
          onClick={reconnectMarketHub}
          className={buttonVariants({ variant: 'outline', size: 'sm' })}
        >
          {t('market.stale.reconnect', { defaultValue: 'Kết nối lại' })}
        </button>
      )}
    </div>
  )
}