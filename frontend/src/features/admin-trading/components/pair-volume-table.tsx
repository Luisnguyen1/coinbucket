import { useTranslation } from 'react-i18next'

import { TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { AdminDataTable, AdminEmptyState } from '@/features/admin/components/admin-states'
import type { ExchangeOpsPair } from '@/lib/api/types'
import { useFormat } from '@/lib/format'

import { useAmountFormat } from '../lib/format'

/** ADX-002: khối lượng 24h và giá trị lệnh đang mở theo từng cặp. */
export function PairVolumeTable({ pairs }: { pairs: ExchangeOpsPair[] }) {
  const { t } = useTranslation()
  const { number } = useFormat()
  const { amount, money } = useAmountFormat()

  return (
    <section className="flex flex-col gap-3">
      <h2 className="text-sm font-medium">{t('admin.ops.pairTable.title')}</h2>
      <AdminDataTable maxHeight="max-h-none">
        <TableHeader>
          <TableRow className="hover:bg-transparent">
            <TableHead>{t('admin.ops.pairTable.columns.pair')}</TableHead>
            <TableHead className="text-right">
              {t('admin.ops.pairTable.columns.volume24h')}
            </TableHead>
            <TableHead className="text-right">
              {t('admin.ops.pairTable.columns.quoteVolume24h')}
            </TableHead>
            <TableHead className="text-right">
              {t('admin.ops.pairTable.columns.trades24h')}
            </TableHead>
            <TableHead className="text-right">
              {t('admin.ops.pairTable.columns.openOrders')}
            </TableHead>
            <TableHead className="hidden text-right md:table-cell">
              {t('admin.ops.pairTable.columns.openNotional')}
            </TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {pairs.length === 0 ? (
            <TableRow className="hover:bg-transparent">
              <TableCell colSpan={6}>
                <AdminEmptyState title={t('admin.ops.engineTable.empty')} />
              </TableCell>
            </TableRow>
          ) : (
            pairs.map((pair) => (
              <TableRow key={pair.symbol}>
                <TableCell className="font-mono text-xs font-medium">{pair.symbol}</TableCell>
                <TableCell className="text-right tabular-nums">{amount(pair.volume24h)}</TableCell>
                <TableCell className="text-right tabular-nums">
                  {money(pair.quoteVolume24h)}
                </TableCell>
                <TableCell className="text-right tabular-nums">
                  {number(pair.tradeCount24h)}
                </TableCell>
                <TableCell className="text-right tabular-nums">
                  {number(pair.openOrders.bidCount)} / {number(pair.openOrders.askCount)}
                </TableCell>
                <TableCell className="hidden text-right tabular-nums md:table-cell">
                  {money(pair.openOrders.bidNotional)} / {money(pair.openOrders.askNotional)}
                </TableCell>
              </TableRow>
            ))
          )}
        </TableBody>
      </AdminDataTable>
    </section>
  )
}
