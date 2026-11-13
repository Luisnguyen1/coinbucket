import { useTranslation } from 'react-i18next'

import { cn } from '@/lib/utils'

import { useHubStatus, type HubStatus } from '../hooks/use-market-hub'

const STATUS_STYLES: Record<HubStatus, string> = {
  live: 'text-up',
  connecting: 'text-warning-strong',
  reconnecting: 'text-warning-strong',
  offline: 'text-muted-foreground',
}

type HubStatusBadgeProps = {
  /** Omit to read the root layout's single market hub connection. */
  status?: HubStatus
  className?: string
}

/**
 * Quiet connection pill for data surfaces: a state-colored dot plus the status
 * word ("Trực tiếp / Live"). Deliberately static — the live flash layer already
 * carries the page's continuous motion budget.
 */
export function HubStatusBadge({ status, className }: HubStatusBadgeProps) {
  const { t } = useTranslation()
  const current = useHubStatus()
  const active = status ?? current

  return (
    <span
      role="status"
      aria-label={t('common.liveFeed') + ' — ' + t(`nav.status.${active}`)}
      className={cn(
        'inline-flex h-7 items-center gap-1.5 rounded-full border bg-card px-2.5 text-xs font-medium',
        STATUS_STYLES[active],
        className,
      )}
    >
      <span aria-hidden className="size-1.5 rounded-full bg-current" />
      {t(`nav.status.${active}`)}
    </span>
  )
}
