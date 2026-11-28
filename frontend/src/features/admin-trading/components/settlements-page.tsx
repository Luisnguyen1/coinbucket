import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import type { TFunction } from 'i18next'
import { ReceiptText } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import {
  AdminDataTable,
  AdminEmptyState,
  AdminErrorState,
  AdminPageHeader,
} from '@/features/admin/components/admin-states'
import { useAdminFormat } from '@/features/admin/lib/format'
import { Pagination } from '@/features/market/components/pagination'
import type { SettlementJob } from '@/lib/api/types'
import { useFormat } from '@/lib/format'

import { adminTradingQueries, type SettlementStatus } from '../api/admin-trading-api'
import { useAmountFormat } from '../lib/format'
import { SettlementRetryDialog } from './settlement-retry-dialog'

const PAGE_SIZE = 25

const STATUSES: SettlementStatus[] = ['failed', 'pending', 'settled', 'all']

export type SettlementsSearchState = { status: SettlementStatus; page: number }

/** ADX-002: danh sách job quyết toán theo trạng thái, kèm thao tác thử lại có audit. */
export function SettlementsPage({
  search,
  onSearchChange,
}: {
  search: SettlementsSearchState
  onSearchChange: (next: SettlementsSearchState) => void
}) {
  const { t } = useTranslation()
  const jobs = useQuery(adminTradingQueries.settlementJobs({ ...search, pageSize: PAGE_SIZE }))
  const [selected, setSelected] = useState<SettlementJob | null>(null)

  return (
    <div className="flex flex-col gap-6">
      <AdminPageHeader
        title={t('admin.settlements.title')}
        subtitle={t('admin.settlements.subtitle')}
      />

      <Tabs
        value={search.status}
        onValueChange={(value) => onSearchChange({ status: value as SettlementStatus, page: 1 })}
      >
        <TabsList>
          {STATUSES.map((status) => (
            <TabsTrigger key={status} value={status}>
              {t(`admin.settlements.filters.${status}`)}
            </TabsTrigger>
          ))}
        </TabsList>
      </Tabs>

      {jobs.isError ? (
        <AdminErrorState error={jobs.error} onRetry={() => void jobs.refetch()} />
      ) : (
        <>
          <AdminDataTable>
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead>{t('admin.settlements.columns.trade')}</TableHead>
                <TableHead>{t('admin.settlements.columns.pair')}</TableHead>
                <TableHead className="text-right">{t('admin.settlements.columns.price')}</TableHead>
                <TableHead className="text-right">
                  {t('admin.settlements.columns.quantity')}
                </TableHead>
                <TableHead className="hidden md:table-cell">
                  {t('admin.settlements.columns.executedAt')}
                </TableHead>
                <TableHead className="text-right">{t('admin.settlements.columns.age')}</TableHead>
                <TableHead className="hidden lg:table-cell">
                  {t('admin.settlements.columns.settledAt')}
                </TableHead>
                <TableHead className="text-right">
                  {t('admin.settlements.columns.action')}
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {jobs.isLoading ? (
                <SkeletonRows />
              ) : jobs.data && jobs.data.items.length > 0 ? (
                jobs.data.items.map((job) => (
                  <SettlementRow key={job.tradeId} job={job} onRetry={() => setSelected(job)} />
                ))
              ) : (
                <TableRow className="hover:bg-transparent">
                  <TableCell colSpan={8}>
                    <AdminEmptyState
                      icon={<ReceiptText aria-hidden className="size-5 text-muted-foreground" />}
                      title={t('admin.settlements.empty')}
                    />
                  </TableCell>
                </TableRow>
              )}
            </TableBody>
          </AdminDataTable>

          {jobs.data ? (
            <Pagination
              page={jobs.data.page}
              pageSize={jobs.data.pageSize}
              totalCount={jobs.data.totalCount}
              onPageChange={(page) => onSearchChange({ ...search, page })}
            />
          ) : null}
        </>
      )}

      {selected ? (
        <SettlementRetryDialog
          job={selected}
          open
          onOpenChange={(open) => {
            if (!open) setSelected(null)
          }}
        />
      ) : null}
    </div>
  )
}

function SettlementRow({ job, onRetry }: { job: SettlementJob; onRetry: () => void }) {
  const { t } = useTranslation()
  const { shortId } = useAdminFormat()
  const { dateTime } = useFormat()
  const { amount } = useAmountFormat()

  return (
    <TableRow>
      <TableCell className="font-mono text-xs">{shortId(job.tradeId)}</TableCell>
      <TableCell className="font-mono text-xs font-medium">{job.pair}</TableCell>
      <TableCell className="text-right tabular-nums">{amount(job.price)}</TableCell>
      <TableCell className="text-right tabular-nums">{amount(job.quantity)}</TableCell>
      <TableCell className="hidden text-xs text-muted-foreground md:table-cell">
        {dateTime(job.executedAt)}
      </TableCell>
      <TableCell className="text-right tabular-nums">{formatAge(job.ageSeconds, t)}</TableCell>
      <TableCell className="hidden lg:table-cell">
        {job.settledAt ? (
          <span className="text-xs text-muted-foreground">{dateTime(job.settledAt)}</span>
        ) : (
          <Badge variant="warning">{t('admin.settlements.pendingBadge')}</Badge>
        )}
      </TableCell>
      <TableCell className="text-right">
        {job.settledAt ? (
          <Badge variant="success">{t('admin.settlements.settledBadge')}</Badge>
        ) : (
          <Button variant="outline" size="sm" onClick={onRetry}>
            {t('admin.settlements.retry')}
          </Button>
        )}
      </TableCell>
    </TableRow>
  )
}

function SkeletonRows() {
  return (
    <>
      {Array.from({ length: 8 }, (_, index) => (
        <TableRow key={index} className="hover:bg-transparent">
          <TableCell colSpan={8}>
            <div className="h-5 w-full animate-pulse rounded bg-muted" />
          </TableCell>
        </TableRow>
      ))}
    </>
  )
}

function formatAge(seconds: number, t: TFunction) {
  if (seconds < 60) return t('admin.settlements.ageSeconds', { count: seconds })
  const minutes = Math.floor(seconds / 60)
  if (minutes < 60) return t('admin.settlements.ageMinutes', { count: minutes })
  return t('admin.settlements.ageHours', { count: Math.floor(minutes / 60) })
}
