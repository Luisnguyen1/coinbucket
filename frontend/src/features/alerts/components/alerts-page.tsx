import { Link } from '@tanstack/react-router'
import { BellRing, Trash2 } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { buttonVariants } from '@/components/ui/button'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { CoinIcon } from '@/features/market/components/coin-icon'
import { LivePrice } from '@/features/market/components/live-price'
import { useCoin } from '@/features/market/hooks/use-market-queries'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import type { PriceAlert, PriceAlertStatus } from '../api/types'
import { useDeletePriceAlert, usePriceAlerts } from '../hooks/use-alerts'
import { AlertStatusChip, KindGlyph, TriggerNote, alertCondition } from './alert-bits'

const FILTERS: Array<PriceAlertStatus | 'all'> = ['all', 'active', 'triggered', 'canceled']

/**
 * /account/alerts — every alert of the caller with status filter and cancel.
 * Triggered alerts also land in the notifications bell (backend pushes them);
 * this page is the management view.
 */
export function AlertsPage() {
  const { t } = useTranslation()
  const [filter, setFilter] = useState<PriceAlertStatus | 'all'>('all')
  const alerts = usePriceAlerts(filter === 'all' ? undefined : filter, true)
  const remove = useDeletePriceAlert()

  return (
    <div className="flex flex-col gap-6">
      <div className="enter-up flex flex-col gap-1">
        <h2 className="text-lg font-semibold tracking-tight">{t('alerts.pageTitle')}</h2>
        <p className="text-sm text-muted-foreground">{t('alerts.pageDescription')}</p>
      </div>

      <Tabs
        value={filter}
        onValueChange={(next) => setFilter(next as PriceAlertStatus | 'all')}
        className="enter-up enter-delay-1"
      >
        <TabsList className="flex-wrap">
          {FILTERS.map((f) => (
            <TabsTrigger key={f} value={f}>
              {t(f === 'all' ? 'alerts.statusAll' : `alerts.status_${f}`)}
            </TabsTrigger>
          ))}
        </TabsList>
      </Tabs>

      <div className="enter-up enter-delay-2">
        {alerts.isError ? (
          <p className="py-10 text-center text-sm text-destructive">
            {t('alerts.loadError', { message: alerts.error.message })}
          </p>
        ) : alerts.isLoading || !alerts.data ? (
          <AlertsSkeleton />
        ) : alerts.data.length === 0 ? (
          <AlertsEmptyState />
        ) : (
          <div className="rounded-xl border bg-card">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>{t('alerts.colCoin')}</TableHead>
                  <TableHead>{t('alerts.colCondition')}</TableHead>
                  <TableHead className="hidden sm:table-cell">
                    {t('alerts.colCurrent')}
                  </TableHead>
                  <TableHead>{t('alerts.colStatus')}</TableHead>
                  <TableHead className="hidden sm:table-cell">{t('alerts.colCreated')}</TableHead>
                  <TableHead className="hidden md:table-cell">{t('alerts.colTriggered')}</TableHead>
                  <TableHead className="w-12" aria-label={t('alerts.colActions')} />
                </TableRow>
              </TableHeader>
              <TableBody>
                {alerts.data.map((alert) => (
                  <AlertRow
                    key={alert.id}
                    alert={alert}
                    onCancel={(id) =>
                      remove.mutate(id, {
                        onSuccess: () => toast.success(t('alerts.canceledToast')),
                      })
                    }
                    cancelPending={remove.isPending}
                  />
                ))}
              </TableBody>
            </Table>
          </div>
        )}
      </div>
    </div>
  )
}

/** One management row: brand glyph, condition with direction glyph, live current price. */
function AlertRow({
  alert,
  onCancel,
  cancelPending,
}: {
  alert: PriceAlert
  onCancel: (id: string) => void
  cancelPending: boolean
}) {
  const { t } = useTranslation()
  const fmt = useFormat()
  const coin = useCoin(alert.slug)

  return (
    <TableRow>
      <TableCell>
        <Link
          to="/coins/$slug"
          params={{ slug: alert.slug }}
          className="group flex items-center gap-2.5 rounded-md focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
        >
          <CoinIcon
            src={coin.data?.imageUrl ?? null}
            symbol={alert.symbol}
            slug={alert.slug}
            className="size-8"
          />
          <span className="flex min-w-0 flex-col">
            <span className="font-medium transition-colors group-hover:text-link">
              {alert.symbol}
            </span>
            <span className="truncate text-xs lowercase text-muted-foreground">{alert.slug}</span>
          </span>
        </Link>
      </TableCell>
      <TableCell>
        <div className="flex flex-col gap-0.5">
          <span className="flex items-center gap-1.5">
            <KindGlyph kind={alert.kind} />
            {alertCondition(alert, t)}
          </span>
          <TriggerNote alert={alert} />
        </div>
      </TableCell>
      <TableCell className="hidden text-[13px] sm:table-cell">
        {coin.isError ? (
          <span className="text-muted-foreground">Chưa có</span>
        ) : coin.isLoading || !coin.data ? (
          // Real price on its way — never fake one.
          <div aria-hidden className="skeleton-shimmer h-4 w-20 rounded bg-muted" />
        ) : (
          <LivePrice valueUsd={coin.data.price} />
        )}
      </TableCell>
      <TableCell>
        <AlertStatusChip status={alert.status} />
      </TableCell>
      <TableCell className="hidden text-muted-foreground tabular-nums sm:table-cell">
        {fmt.date(alert.createdAt)}
      </TableCell>
      <TableCell className="hidden text-muted-foreground tabular-nums md:table-cell">
        {alert.triggeredAt ? fmt.dateTime(alert.triggeredAt) : '—'}
      </TableCell>
      <TableCell className="px-1">
        {alert.status === 'active' && (
          <button
            type="button"
            className="inline-flex size-11 items-center justify-center rounded-md text-muted-foreground transition-colors hover:bg-accent hover:text-destructive focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
            aria-label={t('alerts.cancel')}
            disabled={cancelPending}
            onClick={() => onCancel(alert.id)}
          >
            <Trash2 aria-hidden className="size-4" />
          </button>
        )}
      </TableCell>
    </TableRow>
  )
}

/** Shimmer rows in the table's own silhouette — loading never fakes data. */
function AlertsSkeleton() {
  return (
    <div className="rounded-xl border bg-card" aria-hidden>
      <div className="flex flex-col divide-y">
        {Array.from({ length: 5 }, (_, i) => (
          <div key={i} className="flex items-center gap-4 px-4 py-3.5">
            <div className="skeleton-shimmer size-8 shrink-0 rounded-full bg-muted" />
            <div className="skeleton-shimmer h-4 min-w-0 flex-1 rounded bg-muted" />
            <div className="skeleton-shimmer hidden h-4 w-24 rounded bg-muted sm:block" />
            <div className="skeleton-shimmer h-5 w-20 shrink-0 rounded bg-muted" />
          </div>
        ))}
      </div>
    </div>
  )
}

/** Designed empty state: amber bell composition, honest copy, one clear CTA. */
function AlertsEmptyState() {
  const { t } = useTranslation()

  return (
    <div className="flex flex-col items-center gap-4 rounded-xl border bg-card px-6 py-16 text-center">
      <span
        aria-hidden
        className="relative flex size-14 items-center justify-center rounded-2xl border border-primary/25 bg-primary/10"
      >
        <BellRing className="size-6 text-primary" />
      </span>
      <div className="flex flex-col gap-1.5">
        <h3 className="text-base font-semibold tracking-tight">{t('alerts.emptyTitle')}</h3>
        <p className="mx-auto max-w-md text-sm leading-relaxed text-muted-foreground">
          {t('alerts.empty')}
        </p>
      </div>
      <Link to="/" className={cn(buttonVariants(), 'mt-1')}>
        {t('watchlist.browse')}
      </Link>
    </div>
  )
}
