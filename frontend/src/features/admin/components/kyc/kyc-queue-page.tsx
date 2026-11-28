import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Inbox } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { adminQueries, type KycQueueStatus, type KycReview } from '@/features/admin/api/admin-api'
import { useAdminFormat } from '@/features/admin/lib/format'
import { useFormat } from '@/lib/format'
import { Pagination } from '@/features/market/components/pagination'
import { cn } from '@/lib/utils'

import {
  AdminDataTable,
  AdminEmptyState,
  AdminErrorState,
  AdminPageHeader,
  PersonAvatar,
} from '../admin-states'
import { DecisionDialog } from './decision-dialog'

const PAGE_SIZE = 20
const STATUS_FILTERS: Array<KycQueueStatus | undefined> = [
  undefined,
  'open',
  'approved',
  'rejected',
]

export type KycQueueState = { status?: KycQueueStatus; page: number }

/** Manual KYC review queue over GET /api/kyc/admin/reviews. */
export function KycQueuePage({
  state,
  onStateChange,
}: {
  state: KycQueueState
  onStateChange: (next: KycQueueState) => void
}) {
  const { t } = useTranslation()
  const [decisionReview, setDecisionReview] = useState<KycReview | null>(null)
  const queue = useQuery(adminQueries.kycReviews({ ...state, pageSize: PAGE_SIZE }))

  return (
    <div className="flex flex-col gap-6">
      <AdminPageHeader
        title={t('admin.kyc.queue.title')}
        subtitle={t('admin.kyc.queue.subtitle')}
      />

      <div className="flex flex-wrap items-center gap-1.5" role="group">
        {STATUS_FILTERS.map((status) => {
          const active = state.status === status
          return (
            <Button
              key={status ?? 'all'}
              type="button"
              variant={active ? 'secondary' : 'ghost'}
              size="sm"
              aria-pressed={active}
              onClick={() => onStateChange({ status, page: 1 })}
            >
              {status ? t(`admin.status.${status}`) : t('admin.kyc.queue.statusAll')}
            </Button>
          )
        })}
      </div>

      {queue.isError ? (
        <AdminErrorState error={queue.error} onRetry={() => void queue.refetch()} />
      ) : (
        <>
          <AdminDataTable>
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead>{t('admin.kyc.queue.columns.user')}</TableHead>
                <TableHead className="w-16">{t('admin.kyc.queue.columns.tier')}</TableHead>
                <TableHead className="w-28">{t('admin.kyc.queue.columns.status')}</TableHead>
                <TableHead>{t('admin.kyc.queue.columns.submittedAt')}</TableHead>
                <TableHead className="hidden lg:table-cell">
                  {t('admin.kyc.queue.columns.decidedBy')}
                </TableHead>
                <TableHead className="hidden max-w-48 truncate md:table-cell">
                  {t('admin.kyc.queue.columns.note')}
                </TableHead>
                <TableHead className="w-24" aria-label={t('admin.kyc.queue.decide')} />
              </TableRow>
            </TableHeader>
            <TableBody>
              {queue.isLoading ? (
                Array.from({ length: 6 }, (_, row) => (
                  <TableRow key={row}>
                    {Array.from({ length: 7 }, (_, col) => (
                      <TableCell key={col}>
                        <Skeleton className="h-4 w-full max-w-20" />
                      </TableCell>
                    ))}
                  </TableRow>
                ))
              ) : queue.data && queue.data.items.length > 0 ? (
                queue.data.items.map((review) => (
                  <QueueRow key={review.id} review={review} onDecide={setDecisionReview} />
                ))
              ) : (
                <TableRow className="hover:bg-transparent">
                  <TableCell colSpan={7}>
                    <AdminEmptyState
                      icon={<Inbox aria-hidden className="size-5 text-muted-foreground" />}
                      title={t('admin.kyc.queue.empty')}
                    />
                  </TableCell>
                </TableRow>
              )}
            </TableBody>
          </AdminDataTable>

          {queue.data ? (
            <Pagination
              page={queue.data.page}
              pageSize={queue.data.pageSize}
              totalCount={queue.data.totalCount}
              onPageChange={(page) => onStateChange({ ...state, page })}
            />
          ) : null}
        </>
      )}

      {decisionReview ? (
        <DecisionDialog
          review={decisionReview}
          open={decisionReview !== null}
          onOpenChange={(open) => {
            if (!open) setDecisionReview(null)
          }}
        />
      ) : null}
    </div>
  )
}

function QueueRow({
  review,
  onDecide,
}: {
  review: KycReview
  onDecide: (review: KycReview) => void
}) {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const { shortId } = useAdminFormat()
  const isOpen = review.status === 'open'
  const note = review.decisionNote ?? review.providerNote

  return (
    <TableRow>
      <TableCell>
        <span className="flex items-center gap-2.5">
          <PersonAvatar />
          <span className="font-mono text-xs" title={review.userId}>
            {shortId(review.userId)}
          </span>
        </span>
      </TableCell>
      <TableCell className="text-muted-foreground tabular-nums">
        {t('admin.common.tier', { tier: review.tier })}
      </TableCell>
      <TableCell>
        <StatusChip status={review.status} />
      </TableCell>
      <TableCell className="text-muted-foreground tabular-nums">
        {dateTime(review.createdAt)}
      </TableCell>
      <TableCell className="hidden lg:table-cell">
        {review.decidedBy ? (
          <span className="font-mono text-xs" title={review.decidedBy}>
            {shortId(review.decidedBy)}
          </span>
        ) : (
          <span className="text-muted-foreground">—</span>
        )}
      </TableCell>
      <TableCell
        className="hidden max-w-48 truncate text-muted-foreground md:table-cell"
        title={note ?? undefined}
      >
        {note ?? '—'}
      </TableCell>
      <TableCell className="text-right">
        {isOpen ? (
          <Button type="button" variant="outline" size="sm" onClick={() => onDecide(review)}>
            {t('admin.kyc.queue.decide')}
          </Button>
        ) : null}
      </TableCell>
    </TableRow>
  )
}

export function StatusChip({ status }: { status: string }) {
  const { t } = useTranslation()
  const known: Record<string, 'secondary' | 'up' | 'down'> = {
    open: 'secondary',
    approved: 'up',
    rejected: 'down',
  }

  return (
    <Badge
      variant={known[status] ?? 'outline'}
      className={cn(status === 'open' && 'text-foreground')}
    >
      {status === 'open' || status === 'approved' || status === 'rejected'
        ? t(`admin.status.${status}`)
        : status}
    </Badge>
  )
}
