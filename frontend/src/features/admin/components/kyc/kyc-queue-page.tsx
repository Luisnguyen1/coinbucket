import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from '@tanstack/react-router'
import { Inbox } from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import { TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import {
  adminApi,
  adminKeys,
  adminQueries,
  type ReviewQueueItem,
  type ReviewQueueStatus,
} from '@/features/admin/api/admin-api'
import { useAdminFormat } from '@/features/admin/lib/format'
import { useFormat } from '@/lib/format'
import { Pagination } from '@/features/market/components/pagination'

import { AdminDataTable, AdminEmptyState, AdminErrorState, AdminPageHeader, PersonAvatar } from '../admin-states'

const PAGE_SIZE = 25
const STATUS_FILTERS: ReviewQueueStatus[] = ['InReview', 'Pending', 'ResubmissionRequested']

export type KycQueueState = { status: ReviewQueueStatus; assignedToMe: boolean; page: number }

export function KycQueuePage({
  state,
  onStateChange,
}: {
  state: KycQueueState
  onStateChange: (next: KycQueueState) => void
}) {
  const { t } = useTranslation()
  const queryClient = useQueryClient()
  const queue = useQuery(adminQueries.reviewQueue({ ...state, pageSize: PAGE_SIZE }))
  const claim = useMutation({
    mutationFn: (verificationId: string) => adminApi.claimReview(verificationId),
    onSuccess: async () => {
      await queryClient.invalidateQueries({ queryKey: adminKeys.kyc.reviews() })
    },
    onError: () => toast.error(t('admin.kyc.queue.claimFailed')),
  })

  return (
    <div className="flex flex-col gap-6">
      <AdminPageHeader title={t('admin.kyc.queue.title')} subtitle={t('admin.kyc.queue.subtitle')} />

      <div className="flex flex-wrap items-center gap-1.5" role="group">
        {STATUS_FILTERS.map((status) => {
          const active = state.status === status
          return (
            <Button
              key={status}
              type="button"
              variant={active ? 'secondary' : 'ghost'}
              size="sm"
              aria-pressed={active}
              onClick={() => onStateChange({ ...state, status, page: 1 })}
            >
              {t(`admin.kyc.queue.status.${status}`)}
            </Button>
          )
        })}
        <Button
          type="button"
          variant={state.assignedToMe ? 'secondary' : 'ghost'}
          size="sm"
          aria-pressed={state.assignedToMe}
          onClick={() => onStateChange({ ...state, assignedToMe: !state.assignedToMe, page: 1 })}
        >
          {t('admin.kyc.queue.assignedToMe')}
        </Button>
      </div>

      {queue.isError ? (
        <AdminErrorState error={queue.error} onRetry={() => void queue.refetch()} />
      ) : (
        <>
          <AdminDataTable>
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead>{t('admin.kyc.queue.columns.user')}</TableHead>
                <TableHead>{t('admin.kyc.queue.columns.tier')}</TableHead>
                <TableHead>{t('admin.kyc.queue.columns.status')}</TableHead>
                <TableHead>{t('admin.kyc.queue.columns.waiting')}</TableHead>
                <TableHead>{t('admin.kyc.queue.columns.assigned')}</TableHead>
                <TableHead className="w-28" />
              </TableRow>
            </TableHeader>
            <TableBody>
              {queue.isLoading ? (
                Array.from({ length: 6 }, (_, row) => (
                  <TableRow key={row}>
                    {Array.from({ length: 6 }, (_, col) => (
                      <TableCell key={col}><Skeleton className="h-4 w-full max-w-20" /></TableCell>
                    ))}
                  </TableRow>
                ))
              ) : queue.data && queue.data.items.length > 0 ? (
                queue.data.items.map((item) => (
                  <QueueRow
                    key={item.verificationId}
                    item={item}
                    claiming={claim.isPending}
                    onClaim={() => claim.mutate(item.verificationId)}
                  />
                ))
              ) : (
                <TableRow className="hover:bg-transparent">
                  <TableCell colSpan={6}>
                    <AdminEmptyState icon={<Inbox aria-hidden className="size-5 text-muted-foreground" />} title={t('admin.kyc.queue.empty')} />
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
    </div>
  )
}

function QueueRow({ item, claiming, onClaim }: { item: ReviewQueueItem; claiming: boolean; onClaim: () => void }) {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const { shortId } = useAdminFormat()
  return (
    <TableRow>
      <TableCell>
        <span className="flex items-center gap-2.5">
          <PersonAvatar />
          <span className="font-mono text-xs" title={item.userId}>{shortId(item.userId)}</span>
        </span>
      </TableCell>
      <TableCell className="text-muted-foreground">{item.targetTier}</TableCell>
      <TableCell><Badge variant="secondary">{item.status}</Badge></TableCell>
      <TableCell className="text-muted-foreground tabular-nums" title={item.submittedAt ? dateTime(item.submittedAt) : undefined}>
        {t('admin.kyc.queue.waitingMinutes', { minutes: item.waitingMinutes })}
      </TableCell>
      <TableCell className="text-muted-foreground font-mono text-xs">
        {item.assignedReviewerId ? shortId(item.assignedReviewerId) : '—'}
      </TableCell>
      <TableCell className="text-right">
        <div className="flex justify-end gap-2">
          {!item.assignedReviewerId ? (
            <Button type="button" variant="outline" size="sm" disabled={claiming} onClick={onClaim}>
              {t('admin.kyc.queue.claim')}
            </Button>
          ) : null}
          <Link className="inline-flex h-8 items-center rounded-md px-3 text-sm hover:bg-accent" to="/admin/kyc/$verificationId" params={{ verificationId: item.verificationId }}>
            {t('admin.kyc.queue.open')}
          </Link>
        </div>
      </TableCell>
    </TableRow>
  )
}
