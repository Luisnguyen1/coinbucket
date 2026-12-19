import { Link } from '@tanstack/react-router'
import { useQuery } from '@tanstack/react-query'
import { ArrowRight, CircleCheck, CircleX, History, Hourglass, ScrollText } from 'lucide-react'
import type { LucideIcon } from 'lucide-react'
import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import {
  adminQueries,
  isForbidden,
  type AuditChainVerification,
  type AuditEntry,
} from '@/features/admin/api/admin-api'
import { useAdminFormat } from '@/features/admin/lib/format'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import { AdminErrorState, AdminEmptyState, AdminPageHeader, NoPermission } from './admin-states'

type CountQuery = {
  data: number | undefined
  isLoading: boolean
  error: unknown
  refetch: () => void
}

/**
 * Operations dashboard. Every tile reads a real endpoint; there are deliberately no
 * placeholder tiles — a metric without an endpoint does not exist here.
 */
export function DashboardPage() {
  const { t } = useTranslation()
  const verify = useQuery(adminQueries.auditVerify())
  const openCount = useQuery({ ...adminQueries.reviewQueue({ status: 'InReview', page: 1, pageSize: 1 }), select: (r: { totalCount: number }) => r.totalCount })
  const approvedCount = useQuery({ ...adminQueries.reviewQueue({ status: 'Pending', page: 1, pageSize: 1 }), select: (r: { totalCount: number }) => r.totalCount })
  const rejectedCount = useQuery({ ...adminQueries.reviewQueue({ status: 'ResubmissionRequested', page: 1, pageSize: 1 }), select: (r: { totalCount: number }) => r.totalCount })
  const recent = useQuery(adminQueries.auditSearch({ page: 1, pageSize: 6 }))

  const queries = [verify, openCount, approvedCount, rejectedCount, recent]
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

      {/* Stat tiles: one per live counter, each linking to its console. */}
      <div className="enter-up grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <Link
          to="/admin/kyc"
          search={{ status: 'InReview', assignedToMe: false, page: 1 }}
          className="card-hover rounded-xl border bg-card focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
        >
          <StatTile
            icon={Hourglass}
            tint="bg-primary/10 text-primary"
            label={t('admin.kyc.queue.status.InReview')}
            query={openCount}
          />
        </Link>
        <Link
          to="/admin/kyc"
          search={{ status: 'Pending', assignedToMe: false, page: 1 }}
          className="card-hover rounded-xl border bg-card focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
        >
          <StatTile
            icon={CircleCheck}
            tint="bg-up/10 text-up"
            label={t('admin.kyc.queue.status.Pending')}
            query={approvedCount}
          />
        </Link>
        <Link
          to="/admin/kyc"
          search={{ status: 'ResubmissionRequested', assignedToMe: false, page: 1 }}
          className="card-hover rounded-xl border bg-card focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
        >
          <StatTile
            icon={CircleX}
            tint="bg-down/10 text-down"
            label={t('admin.kyc.queue.status.ResubmissionRequested')}
            query={rejectedCount}
          />
        </Link>
        <Link
          to="/admin/audit"
          search={{ page: 1 }}
          className="card-hover rounded-xl border bg-card focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
        >
          <StatTile
            icon={ScrollText}
            tint="bg-secondary text-secondary-foreground"
            label={t('admin.dashboard.entryCount')}
            query={{
              data: verify.data?.entryCount,
              isLoading: verify.isLoading,
              error: verify.error,
              refetch: () => void verify.refetch(),
            }}
            hint={
              verify.data ? (
                <span
                  aria-hidden
                  title={verify.data.isValid ? t('admin.status.valid') : t('admin.status.invalid')}
                  className={cn(
                    'size-2 rounded-full',
                    verify.data.isValid ? 'bg-up' : 'bg-down',
                  )}
                />
              ) : undefined
            }
          />
        </Link>
      </div>

      <div className="enter-up enter-delay-1 grid gap-4 md:grid-cols-2">
        <AuditChainCard state={verify} onRetry={verify.refetch} />
        <RecentActivityCard
          query={recent}
          onRetry={() => void recent.refetch()}
        />
      </div>
    </div>
  )
}

/** One live counter: tinted glyph, tabular number, quiet label — never an invented value. */
function StatTile({
  icon: Icon,
  tint,
  label,
  query,
  hint,
}: {
  icon: LucideIcon
  tint: string
  label: string
  query: CountQuery
  hint?: ReactNode
}) {
  const { number } = useFormat()

  return (
    <div className="flex h-full flex-col gap-3 p-4">
      <div className="flex items-center justify-between gap-2">
        <span aria-hidden className={cn('flex size-8 items-center justify-center rounded-lg', tint)}>
          <Icon className="size-4" />
        </span>
        {hint}
      </div>
      <div className="flex flex-col gap-0.5">
        <span className="text-2xl leading-tight font-semibold tabular-nums">
          {query.isLoading ? (
            <Skeleton className="h-7 w-12" />
          ) : query.error ? (
            <span className="text-muted-foreground">Chưa có</span>
          ) : (
            number(query.data ?? 0)
          )}
        </span>
        <span className="text-xs text-muted-foreground">{label}</span>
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

/** The newest audit entries as a quiet activity feed (actor chip → action → time). */
function RecentActivityCard({
  query,
  onRetry,
}: {
  query: QueryLike<{ items: AuditEntry[] }>
  onRetry: () => void
}) {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const { shortId } = useAdminFormat()
  const entries = query.data?.items ?? []

  return (
    <Card>
      <CardHeader className="flex-row items-center justify-between">
        <CardTitle className="text-base">{t('admin.dashboard.recentActivity')}</CardTitle>
        <History aria-hidden className="size-4 text-muted-foreground" />
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        {query.isLoading ? (
          <div className="flex flex-col gap-2" aria-hidden>
            {Array.from({ length: 5 }, (_, i) => (
              <Skeleton key={i} className="h-5 w-full max-w-72" />
            ))}
          </div>
        ) : query.error ? (
          <AdminErrorState error={query.error} onRetry={onRetry} />
        ) : entries.length === 0 ? (
          <AdminEmptyState
            icon={<History aria-hidden className="size-5 text-muted-foreground" />}
            title={t('admin.dashboard.noActivity')}
          />
        ) : (
          <>
            <ul className="flex flex-col divide-y">
              {entries.map((entry) => (
                <li
                  key={entry.id}
                  className="flex items-center gap-3 py-2 text-[13px] first:pt-0 last:pb-0"
                >
                  <Badge variant="secondary" className="shrink-0 normal-case">
                    {entry.actorType}
                  </Badge>
                  <span className="min-w-0 flex-1 truncate font-mono text-xs" title={entry.action}>
                    {entry.action}
                  </span>
                  <span className="hidden font-mono text-xs text-muted-foreground sm:block">
                    {shortId(entry.actorUserId)}
                  </span>
                  <time className="shrink-0 text-xs text-muted-foreground tabular-nums">
                    {dateTime(entry.occurredAt)}
                  </time>
                </li>
              ))}
            </ul>
            <Link
              to="/admin/audit"
              search={{ page: 1 }}
              className="inline-flex items-center gap-1 text-sm text-link hover:underline"
            >
              {t('admin.dashboard.viewAudit')}
              <ArrowRight aria-hidden className="size-3.5" />
            </Link>
          </>
        )}
      </CardContent>
    </Card>
  )
}
