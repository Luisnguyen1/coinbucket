import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Download, SearchX } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { adminQueries, type AuditEntry, type AuditFilters } from '@/features/admin/api/admin-api'
import { useAuditCsvExport } from '@/features/admin/hooks/use-admin-mutations'
import { useAdminFormat } from '@/features/admin/lib/format'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'
import { Pagination } from '@/features/market/components/pagination'

import { AdminDataTable, AdminEmptyState, AdminErrorState, AdminPageHeader } from '../admin-states'
import { ChainBanner } from './chain-banner'

const PAGE_SIZE = 25

export type AuditSearchState = AuditFilters & { page: number }

/**
 * Audit log console: filter form, chain status, paged results and CSV export over
 * GET /api/audit, /api/audit/verify and /api/audit/export.
 */
export function AuditPage({
  search,
  onSearchChange,
}: {
  search: AuditSearchState
  onSearchChange: (next: AuditSearchState) => void
}) {
  const { t } = useTranslation()
  const entries = useQuery(adminQueries.auditSearch({ ...search, pageSize: PAGE_SIZE }))
  const verify = useQuery(adminQueries.auditVerify())
  const exportCsv = useAuditCsvExport()

  const setFilters = (filters: AuditFilters) => onSearchChange({ ...filters, page: 1 })

  return (
    <div className="flex flex-col gap-6">
      <AdminPageHeader
        title={t('admin.audit.title')}
        subtitle={t('admin.audit.subtitle')}
        actions={
          <Button
            variant="outline"
            size="sm"
            disabled={exportCsv.isPending || entries.isLoading}
            onClick={() => exportCsv.mutate(search)}
          >
            <Download aria-hidden className="size-4" />
            {exportCsv.isPending ? t('admin.audit.exporting') : t('admin.audit.export')}
          </Button>
        }
      />

      <ChainBanner verification={verify.data} isLoading={verify.isLoading} />

      <AuditFilterForm initial={search} onApply={setFilters} />

      {entries.isError ? (
        <AdminErrorState error={entries.error} onRetry={() => void entries.refetch()} />
      ) : (
        <>
          <AdminDataTable>
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead>{t('admin.audit.columns.time')}</TableHead>
                <TableHead>{t('admin.audit.columns.actor')}</TableHead>
                <TableHead>{t('admin.audit.columns.action')}</TableHead>
                <TableHead>{t('admin.audit.columns.subject')}</TableHead>
                <TableHead className="hidden md:table-cell">
                  {t('admin.audit.columns.ip')}
                </TableHead>
                <TableHead className="hidden sm:table-cell">
                  {t('admin.audit.columns.hash')}
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {entries.isLoading ? (
                <SkeletonRows rows={Math.min(PAGE_SIZE, 8)} cols={6} />
              ) : entries.data && entries.data.items.length > 0 ? (
                entries.data.items.map((entry) => <AuditRow key={entry.id} entry={entry} />)
              ) : (
                <TableRow className="hover:bg-transparent">
                  <TableCell colSpan={6}>
                    <AdminEmptyState
                      icon={<SearchX aria-hidden className="size-5 text-muted-foreground" />}
                      title={t('admin.audit.empty')}
                    />
                  </TableCell>
                </TableRow>
              )}
            </TableBody>
          </AdminDataTable>

          {entries.data ? (
            <Pagination
              page={entries.data.page}
              pageSize={entries.data.pageSize}
              totalCount={entries.data.totalCount}
              onPageChange={(page) => onSearchChange({ ...search, page })}
            />
          ) : null}
        </>
      )}
    </div>
  )
}

function AuditRow({ entry }: { entry: AuditEntry }) {
  const { dateTime } = useFormat()
  const { shortId, hashPrefix } = useAdminFormat()

  return (
    <TableRow>
      <TableCell className="text-muted-foreground tabular-nums">
        {dateTime(entry.occurredAt)}
      </TableCell>
      <TableCell>
        <span className="flex items-center gap-1.5">
          <span className="text-xs text-muted-foreground">{entry.actorType}</span>
          <span className="font-mono text-xs" title={entry.actorUserId ?? undefined}>
            {shortId(entry.actorUserId)}
          </span>
        </span>
      </TableCell>
      <TableCell className="font-mono text-xs">{entry.action}</TableCell>
      <TableCell>
        {entry.subjectType ? (
          <span className="flex items-center gap-1.5">
            <span className="text-xs">{entry.subjectType}</span>
            <span
              className="font-mono text-xs text-muted-foreground"
              title={entry.subjectId ?? undefined}
            >
              {shortId(entry.subjectId)}
            </span>
          </span>
        ) : (
          <span className="text-muted-foreground">Chưa có</span>
        )}
      </TableCell>
      <TableCell className="hidden font-mono text-xs text-muted-foreground md:table-cell">
        {entry.ipAddress ?? '—'}
      </TableCell>
      <TableCell className="hidden sm:table-cell">
        <span className="font-mono text-xs" title={entry.hash}>
          {hashPrefix(entry.hash)}
        </span>
      </TableCell>
    </TableRow>
  )
}

function SkeletonRows({ rows, cols }: { rows: number; cols: number }) {
  return (
    <>
      {Array.from({ length: rows }, (_, row) => (
        <TableRow key={row}>
          {Array.from({ length: cols }, (_, col) => (
            <TableCell key={col}>
              <Skeleton className="h-4 w-full max-w-24" />
            </TableCell>
          ))}
        </TableRow>
      ))}
    </>
  )
}

function AuditFilterForm({
  initial,
  onApply,
}: {
  initial: AuditFilters
  onApply: (filters: AuditFilters) => void
}) {
  const { t } = useTranslation()
  const [draft, setDraft] = useState<AuditFilters>(initial)
  const [rangeError, setRangeError] = useState(false)

  const field = (
    key: keyof AuditFilters,
    label: string,
    type = 'text',
    placeholder?: string,
    className?: string,
  ) => (
    <div className="flex min-w-0 flex-col gap-1.5">
      <Label htmlFor={`audit-${key}`} className="text-xs text-muted-foreground">
        {label}
      </Label>
      <Input
        id={`audit-${key}`}
        type={type}
        value={draft[key] ?? ''}
        placeholder={placeholder}
        className={cn('h-8', className)}
        onChange={(event) =>
          setDraft((prev) => ({ ...prev, [key]: event.target.value || undefined }))
        }
      />
    </div>
  )

  const apply = () => {
    const invalidRange = Boolean(draft.from && draft.to) && (draft.from ?? '') > (draft.to ?? '')
    setRangeError(invalidRange)
    if (!invalidRange) onApply(draft)
  }

  const reset = () => {
    setRangeError(false)
    setDraft({})
    onApply({})
  }

  return (
    <form
      className="flex flex-col gap-3"
      onSubmit={(event) => {
        event.preventDefault()
        apply()
      }}
    >
      <div className="grid grid-cols-2 gap-3 sm:grid-cols-3 xl:grid-cols-6">
        {field('actorUserId', t('admin.audit.filters.actor'), 'text', '019a…', 'font-mono')}
        {field('subjectType', t('admin.audit.filters.subjectType'))}
        {field('subjectId', t('admin.audit.filters.subjectId'), 'text', '019a…', 'font-mono')}
        {field('action', t('admin.audit.filters.action'), 'text', 'Identity.')}
        {field('from', t('admin.audit.filters.from'), 'date')}
        {field('to', t('admin.audit.filters.to'), 'date')}
      </div>
      <div className="flex flex-wrap items-center gap-2">
        <Button type="submit" size="sm">
          {t('admin.audit.filters.apply')}
        </Button>
        <Button type="button" variant="ghost" size="sm" onClick={reset}>
          {t('admin.audit.filters.reset')}
        </Button>
        {rangeError ? (
          <p role="alert" className="text-xs text-destructive">
            {t('admin.audit.filters.invalidRange')}
          </p>
        ) : null}
      </div>
    </form>
  )
}
