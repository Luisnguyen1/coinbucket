import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { MoreHorizontal, Pause, Pencil, Play, Plus, RefreshCw, SearchX } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { Skeleton } from '@/components/ui/skeleton'
import { TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import {
  AdminDataTable,
  AdminEmptyState,
  AdminErrorState,
  AdminPageHeader,
} from '@/features/admin/components/admin-states'
import { useFormat } from '@/lib/format'
import type { AdminPair } from '@/lib/api/types'

import { adminTradingQueries } from '../api/admin-trading-api'
import { PairFormDialog } from './pair-form-dialog'
import { PairStatusDialog } from './pair-status-dialog'

type DialogState =
  | { kind: 'create' }
  | { kind: 'edit'; pair: AdminPair }
  | { kind: 'status'; pair: AdminPair }
  | null

/**
 * ADX-001: quản lý cặp giao dịch. Bảng đọc từ /api/trading/admin/pairs; tạo/sửa bộ lọc và
 * tạm dừng/cho giao dịch lại đều đi qua API admin (có audit). Tạm dừng sẽ hủy lệnh đang mở.
 */
export function PairsPage() {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const pairs = useQuery(adminTradingQueries.pairs())
  const [dialog, setDialog] = useState<DialogState>(null)

  const trading = pairs.data?.filter((pair) => pair.status === 'trading').length ?? 0
  const halted = (pairs.data?.length ?? 0) - trading

  return (
    <div className="flex flex-col gap-6">
      <AdminPageHeader
        title={t('admin.pairs.title')}
        subtitle={t('admin.pairs.subtitle')}
        actions={
          <>
            <Button
              variant="outline"
              size="sm"
              disabled={pairs.isFetching}
              onClick={() => void pairs.refetch()}
            >
              <RefreshCw
                aria-hidden
                className={pairs.isFetching ? 'size-4 animate-spin' : 'size-4'}
              />
              {t('admin.common.refresh')}
            </Button>
            <Button size="sm" onClick={() => setDialog({ kind: 'create' })}>
              <Plus aria-hidden className="size-4" />
              {t('admin.pairs.create')}
            </Button>
          </>
        }
      />

      {pairs.isError ? (
        <AdminErrorState error={pairs.error} onRetry={() => void pairs.refetch()} />
      ) : (
        <>
          <p className="text-xs text-muted-foreground">
            {t('admin.pairs.summary', { trading, halted })}
          </p>

          <AdminDataTable>
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead>{t('admin.pairs.columns.pair')}</TableHead>
                <TableHead className="w-28">{t('admin.pairs.columns.status')}</TableHead>
                <TableHead className="text-right">{t('admin.pairs.columns.tickSize')}</TableHead>
                <TableHead className="text-right">{t('admin.pairs.columns.stepSize')}</TableHead>
                <TableHead className="text-right">{t('admin.pairs.columns.minNotional')}</TableHead>
                <TableHead className="text-right">{t('admin.pairs.columns.bandPercent')}</TableHead>
                <TableHead className="w-40">{t('admin.pairs.columns.updatedAt')}</TableHead>
                <TableHead className="w-12" aria-label={t('admin.pairs.actions.label')} />
              </TableRow>
            </TableHeader>
            <TableBody>
              {pairs.isLoading ? (
                Array.from({ length: 5 }, (_, row) => (
                  <TableRow key={row}>
                    {Array.from({ length: 8 }, (_, col) => (
                      <TableCell key={col}>
                        <Skeleton className="h-4 w-full max-w-24" />
                      </TableCell>
                    ))}
                  </TableRow>
                ))
              ) : pairs.data && pairs.data.length > 0 ? (
                pairs.data.map((pair) => (
                  <PairRow
                    key={pair.symbol}
                    pair={pair}
                    updatedAt={dateTime(pair.updatedAt)}
                    onAction={(kind) => setDialog({ kind, pair })}
                  />
                ))
              ) : (
                <TableRow className="hover:bg-transparent">
                  <TableCell colSpan={8}>
                    <AdminEmptyState
                      icon={<SearchX aria-hidden className="size-5 text-muted-foreground" />}
                      title={t('admin.pairs.empty')}
                      body={t('admin.pairs.emptyBody')}
                    />
                  </TableCell>
                </TableRow>
              )}
            </TableBody>
          </AdminDataTable>
        </>
      )}

      {dialog?.kind === 'create' ? (
        <PairFormDialog
          open
          onOpenChange={(open) => {
            if (!open) setDialog(null)
          }}
        />
      ) : null}

      {dialog?.kind === 'edit' ? (
        <PairFormDialog
          pair={dialog.pair}
          open
          onOpenChange={(open) => {
            if (!open) setDialog(null)
          }}
        />
      ) : null}

      {dialog?.kind === 'status' ? (
        <PairStatusDialog
          pair={dialog.pair}
          open
          onOpenChange={(open) => {
            if (!open) setDialog(null)
          }}
        />
      ) : null}
    </div>
  )
}

function PairRow({
  pair,
  updatedAt,
  onAction,
}: {
  pair: AdminPair
  updatedAt: string
  onAction: (kind: 'edit' | 'status') => void
}) {
  const { t } = useTranslation()
  const trading = pair.status === 'trading'

  return (
    <TableRow>
      <TableCell>
        <div className="flex flex-col">
          <span className="font-medium">{pair.symbol}</span>
          <span className="text-xs text-muted-foreground">
            {pair.baseAsset} / {pair.quoteAsset}
          </span>
        </div>
      </TableCell>
      <TableCell>
        <Badge variant={trading ? 'success' : 'warning'}>
          {trading ? t('admin.pairs.status.trading') : t('admin.pairs.status.halted')}
        </Badge>
      </TableCell>
      <TableCell className="text-right font-mono tabular-nums">{pair.tickSize}</TableCell>
      <TableCell className="text-right font-mono tabular-nums">{pair.stepSize}</TableCell>
      <TableCell className="text-right font-mono tabular-nums">{pair.minNotional}</TableCell>
      <TableCell className="text-right font-mono tabular-nums">{pair.bandPercent}%</TableCell>
      <TableCell className="text-muted-foreground">{updatedAt}</TableCell>
      <TableCell>
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <Button
              variant="ghost"
              size="icon"
              className="size-8"
              aria-label={t('admin.pairs.actions.open', { symbol: pair.symbol })}
            >
              <MoreHorizontal aria-hidden className="size-4" />
            </Button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end">
            <DropdownMenuItem onSelect={() => onAction('edit')}>
              <Pencil aria-hidden className="size-4" />
              {t('admin.pairs.actions.edit')}
            </DropdownMenuItem>
            <DropdownMenuSeparator />
            <DropdownMenuItem onSelect={() => onAction('status')}>
              {trading ? (
                <Pause aria-hidden className="size-4" />
              ) : (
                <Play aria-hidden className="size-4" />
              )}
              {trading ? t('admin.pairs.actions.halt') : t('admin.pairs.actions.resume')}
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>
      </TableCell>
    </TableRow>
  )
}
