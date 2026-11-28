import { useQuery } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { ArrowRight, RefreshCw } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button, buttonVariants } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { AdminErrorState, AdminPageHeader } from '@/features/admin/components/admin-states'
import { useFormat } from '@/lib/format'

import { adminTradingQueries } from '../api/admin-trading-api'
import { EngineStatusTable } from './engine-status-table'
import { OpsAlertsBanner } from './ops-alerts-banner'
import { OpsStatCards } from './ops-stat-cards'
import { PairVolumeTable } from './pair-volume-table'

/**
 * ADX-002: dashboard vận hành sàn. Toàn bộ số liệu đến từ một endpoint overview,
 * tự làm mới mỗi 5 giây; không có ô nào là số bịa.
 */
export function OpsPage() {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const overview = useQuery(adminTradingQueries.opsOverview())

  return (
    <div className="flex flex-col gap-6">
      <AdminPageHeader
        title={t('admin.ops.title')}
        subtitle={t('admin.ops.subtitle')}
        actions={
          <>
            <Link
              to="/admin/trading/settlements"
              search={{ status: 'failed', page: 1 }}
              className={buttonVariants({ variant: 'outline', size: 'sm' })}
            >
              {t('admin.ops.viewSettlements')}
              <ArrowRight aria-hidden className="size-4" />
            </Link>
            <Button
              variant="outline"
              size="sm"
              disabled={overview.isFetching}
              onClick={() => void overview.refetch()}
            >
              <RefreshCw
                aria-hidden
                className={overview.isFetching ? 'size-4 animate-spin' : 'size-4'}
              />
              {t('admin.common.refresh')}
            </Button>
          </>
        }
      />

      {overview.isError ? (
        <AdminErrorState error={overview.error} onRetry={() => void overview.refetch()} />
      ) : overview.data ? (
        <>
          <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-muted-foreground">
            <span>{t('admin.ops.updatedAt', { time: dateTime(overview.data.generatedAt) })}</span>
            <span>{t('admin.ops.autoRefresh')}</span>
          </div>

          <OpsAlertsBanner alerts={overview.data.alerts} />
          <OpsStatCards overview={overview.data} />
          <EngineStatusTable pairs={overview.data.pairs} />
          <PairVolumeTable pairs={overview.data.pairs} />
        </>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
          {Array.from({ length: 4 }, (_, index) => (
            <Skeleton key={index} className="h-28 rounded-xl" />
          ))}
        </div>
      )}
    </div>
  )
}
