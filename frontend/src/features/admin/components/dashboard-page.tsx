import { Link } from '@tanstack/react-router'
import { useQuery } from '@tanstack/react-query'
import { ArrowRight, ShieldCheck } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import {
  adminQueries,
  isForbidden,
  type AuditChainVerification,
  type KycQueueStatus,
} from '@/features/admin/api/admin-api'
import { useAdminFormat } from '@/features/admin/lib/format'
import { useFormat } from '@/lib/format'

import { AdminErrorState, AdminPageHeader, NoPermission } from './admin-states'

const QUEUE_STATUSES: KycQueueStatus[] = ['open', 'approved', 'rejected']

/**
 * Operations dashboard. Every tile reads a real endpoint; there are deliberately no
 * placeholder tiles — a metric without an endpoint does not exist here.
 */
export function DashboardPage() {
  const { t } = useTranslation()
  const verify = useQuery(adminQueries.auditVerify())
  const openCount = useQuery(adminQueries.kycReviewCount('open'))
  const approvedCount = useQuery(adminQueries.kycReviewCount('approved'))
  const rejectedCount = useQuery(adminQueries.kycReviewCount('rejected'))

  const queries = [verify, openCount, approvedCount, rejectedCount]
  if (queries.some((query) => isForbidden(query.error))) {
    return (
      <div className="flex flex-col gap-6">
        <AdminPageHeader
          title={t('admin.dashboard.title')}
          subtitle={t('admin.dashboard.subtitle')}
        />
        <NoPermission />
      </div>
    )
  }

  return (
    <div className="flex flex-col gap-6">
      <AdminPageHeader
        title={t('admin.dashboard.title')}
        subtitle={t('admin.dashboard.subtitle')}
      />

      <div className="grid gap-4 md:grid-cols-2">
        <AuditChainCard state={verify} onRetry={verify.refetch} />
        <KycQueueCard
          counts={{
            open: openCount,
            approved: approvedCount,
            rejected: rejectedCount,
          }}
          onRetry={() => {
            void openCount.refetch()
            void approvedCount.refetch()
            void rejectedCount.refetch()
          }}
        />
      </div>
    </div>
  )
}

type QueryLike<T> = {
  data: T | undefined
  isLoading: boolean
  error: unknown
  refetch: () => void
}

function AuditChainCard({
  state,
  onRetry,
}: {
  state: QueryLike<AuditChainVerification>
  onRetry: () => void
}) {
  const { t } = useTranslation()
  const { number } = useFormat()
  const { hashPrefix } = useAdminFormat()
  const verification = state.data

  return (
    <Card>
      <CardHeader className="flex-row items-center justify-between">
        <CardTitle className="text-base">{t('admin.dashboard.auditTitle')}</CardTitle>
        {verification ? (
          <Badge variant={verification.isValid ? 'up' : 'down'}>
            {verification.isValid ? t('admin.status.valid') : t('admin.status.invalid')}
          </Badge>
        ) : null}
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        {state.isLoading ? (
          <>
            <Skeleton className="h-9 w-24" />
            <Skeleton className="h-4 w-48" />
          </>
        ) : state.error ? (
          <AdminErrorState error={state.error} onRetry={onRetry} />
        ) : verification ? (
          <>
            <div className="flex flex-col gap-1">
              <span className="text-3xl font-semibold tabular-nums">
                {number(verification.entryCount)}
              </span>
              <span className="text-xs text-muted-foreground">
                {t('admin.dashboard.entryCount')}
              </span>
            </div>
            <dl className="flex flex-col gap-1 text-[13px]">
              <div className="flex items-center justify-between gap-4">
                <dt className="text-muted-foreground">{t('admin.dashboard.headHash')}</dt>
                <dd
                  className="truncate font-mono text-xs"
                  title={verification.headHash ?? undefined}
                >
                  {hashPrefix(verification.headHash)}
                </dd>
              </div>
              {!verification.isValid && verification.firstBrokenEntryId ? (
                <div className="flex items-center justify-between gap-4">
                  <dt className="text-muted-foreground">{t('admin.audit.chainInvalid')}</dt>
                  <dd className="truncate font-mono text-xs">{verification.firstBrokenEntryId}</dd>
                </div>
              ) : null}
            </dl>
            <Link
              to="/admin/audit"
              search={{ page: 1 }}
              className="inline-flex items-center gap-1 text-sm text-link hover:underline"
            >
              {t('admin.dashboard.viewAudit')}
              <ArrowRight aria-hidden className="size-3.5" />
            </Link>
          </>
        ) : null}
      </CardContent>
    </Card>
  )
}

function KycQueueCard({
  counts,
  onRetry,
}: {
  counts: Record<KycQueueStatus, QueryLike<number | undefined>>
  onRetry: () => void
}) {
  const { t } = useTranslation()
  const { number } = useFormat()
  const firstError = QUEUE_STATUSES.map((status) => counts[status].error).find(Boolean)

  return (
    <Card>
      <CardHeader className="flex-row items-center justify-between">
        <CardTitle className="text-base">{t('admin.dashboard.kycTitle')}</CardTitle>
        <ShieldCheck aria-hidden className="size-4 text-muted-foreground" />
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        {firstError ? (
          <AdminErrorState error={firstError} onRetry={onRetry} />
        ) : (
          <ul className="flex flex-col divide-y">
            {QUEUE_STATUSES.map((status) => {
              const query = counts[status]
              return (
                <li
                  key={status}
                  className="flex items-center justify-between gap-4 py-2 first:pt-0 last:pb-0"
                >
                  <Badge variant={statusVariant(status)}>{t(`admin.status.${status}`)}</Badge>
                  <span className="text-xl font-semibold tabular-nums">
                    {query.isLoading ? <Skeleton className="h-6 w-10" /> : number(query.data ?? 0)}
                  </span>
                </li>
              )
            })}
          </ul>
        )}
        <Link
          to="/admin/kyc"
          search={{ page: 1 }}
          className="inline-flex items-center gap-1 text-sm text-link hover:underline"
        >
          {t('admin.dashboard.viewQueue')}
          <ArrowRight aria-hidden className="size-3.5" />
        </Link>
      </CardContent>
    </Card>
  )
}

function statusVariant(status: KycQueueStatus): 'secondary' | 'up' | 'down' {
  if (status === 'approved') return 'up'
  if (status === 'rejected') return 'down'
  return 'secondary'
}
