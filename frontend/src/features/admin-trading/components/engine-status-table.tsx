import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { AdminDataTable, AdminEmptyState } from '@/features/admin/components/admin-states'
import type { ExchangeOpsPair } from '@/lib/api/types'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

/** ADX-002: bảng sức khỏe từng engine — sequence, snapshot, độ trễ chiếu, hàng đợi, latency. */
export function EngineStatusTable({ pairs }: { pairs: ExchangeOpsPair[] }) {
  const { t } = useTranslation()
  const { number, dateTime } = useFormat()

  return (
    <section className="flex flex-col gap-3">
      <h2 className="text-sm font-medium">{t('admin.ops.engineTable.title')}</h2>
      <AdminDataTable maxHeight="max-h-none">
        <TableHeader>
          <TableRow className="hover:bg-transparent">
            <TableHead>{t('admin.ops.engineTable.columns.pair')}</TableHead>
            <TableHead>{t('admin.ops.engineTable.columns.engine')}</TableHead>
            <TableHead>{t('admin.ops.engineTable.columns.pairStatus')}</TableHead>
            <TableHead className="text-right">
              {t('admin.ops.engineTable.columns.sequence')}
            </TableHead>
            <TableHead className="text-right">
              {t('admin.ops.engineTable.columns.projectionLag')}
            </TableHead>
            <TableHead className="text-right">{t('admin.ops.engineTable.columns.queue')}</TableHead>
            <TableHead className="hidden text-right lg:table-cell">
              {t('admin.ops.engineTable.columns.latency')}
            </TableHead>
            <TableHead className="hidden lg:table-cell">
              {t('admin.ops.engineTable.columns.lastCommand')}
            </TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {pairs.length === 0 ? (
            <TableRow className="hover:bg-transparent">
              <TableCell colSpan={8}>
                <AdminEmptyState title={t('admin.ops.engineTable.empty')} />
              </TableCell>
            </TableRow>
          ) : (
            pairs.map((pair) => {
              const engine = pair.engine
              return (
                <TableRow key={pair.symbol}>
                  <TableCell className="font-mono text-xs font-medium">{pair.symbol}</TableCell>
                  <TableCell>
                    {engine.recovering ? (
                      <Badge variant="warning">{t('admin.ops.engineTable.recovering')}</Badge>
                    ) : engine.available ? (
                      <Badge variant="success">{t('admin.ops.engineTable.available')}</Badge>
                    ) : (
                      <Badge variant="destructive">{t('admin.ops.engineTable.unavailable')}</Badge>
                    )}
                  </TableCell>
                  <TableCell>
                    <Badge variant={pair.status === 'trading' ? 'up' : 'destructive'}>
                      {pair.status === 'trading'
                        ? t('admin.ops.engineTable.trading')
                        : t('admin.ops.engineTable.halted')}
                    </Badge>
                  </TableCell>
                  <TableCell className="text-right tabular-nums">
                    {number(engine.lastSequence)}
                    <span className="text-muted-foreground">
                      {' '}
                      / {number(engine.lastSnapshotSequence)}
                    </span>
                  </TableCell>
                  <TableCell
                    className={cn(
                      'text-right tabular-nums',
                      pair.projectionLag > 0 && 'text-warning-strong',
                    )}
                  >
                    {number(pair.projectionLag)}
                  </TableCell>
                  <TableCell className="text-right tabular-nums">
                    {number(engine.queueDepth)}
                  </TableCell>
                  <TableCell className="hidden text-right tabular-nums lg:table-cell">
                    {engine.commandLatencyP50Ms.toFixed(1)} /{' '}
                    {engine.commandLatencyP99Ms.toFixed(1)} ms
                  </TableCell>
                  <TableCell className="hidden text-xs text-muted-foreground lg:table-cell">
                    {dateTime(engine.lastCommandAt)}
                  </TableCell>
                </TableRow>
              )
            })
          )}
        </TableBody>
      </AdminDataTable>
    </section>
  )
}
