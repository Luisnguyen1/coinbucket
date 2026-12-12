import { ChevronLeft, ChevronRight } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

type PaginationProps = {
  page: number
  pageSize: number
  totalCount: number
  onPageChange: (page: number) => void
  /** Summary count and page chip are repeated elsewhere: render only prev/next. */
  compact?: boolean
}

/** Quiet footer of data tables: range read-out on the left, prev/next on the right. */
export function Pagination({
  page,
  pageSize,
  totalCount,
  onPageChange,
  compact = false,
}: PaginationProps) {
  const { t } = useTranslation()
  const { number } = useFormat()
  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize))
  const from = totalCount === 0 ? 0 : (page - 1) * pageSize + 1
  const to = Math.min(page * pageSize, totalCount)

  return (
    <div
      className={cn(
        'flex flex-wrap items-center gap-x-4 gap-y-2 text-sm text-muted-foreground',
        compact ? 'justify-end' : 'justify-between',
      )}
    >
      {!compact && (
        <span className="tabular-nums">
          {t('market.pagination.showing', { from, to, total: number(totalCount) })}
        </span>
      )}
      <div className="flex items-center gap-1.5">
        <Button
          variant="outline"
          size="sm"
          className="gap-1"
          disabled={page <= 1}
          aria-label={t('market.pagination.prev')}
          onClick={() => onPageChange(page - 1)}
        >
          <ChevronLeft aria-hidden className="size-4" />
          <span className="hidden sm:inline">{t('market.pagination.prev')}</span>
        </Button>
        {!compact && (
          <span className="inline-flex h-8 min-w-14 items-center justify-center rounded-md border px-2 text-xs font-medium tabular-nums">
            {page} / {totalPages}
          </span>
        )}
        <Button
          variant="outline"
          size="sm"
          className="gap-1"
          disabled={page >= totalPages}
          aria-label={t('market.pagination.next')}
          onClick={() => onPageChange(page + 1)}
        >
          <span className="hidden sm:inline">{t('market.pagination.next')}</span>
          <ChevronRight aria-hidden className="size-4" />
        </Button>
      </div>
    </div>
  )
}
