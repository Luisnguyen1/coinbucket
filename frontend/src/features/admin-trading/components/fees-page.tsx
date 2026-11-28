import { useMemo, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Percent, RefreshCw } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import { TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import {
  AdminDataTable,
  AdminEmptyState,
  AdminErrorState,
  AdminPageHeader,
} from '@/features/admin/components/admin-states'
import type { FeeTier } from '@/lib/api/types'
import { useFormat } from '@/lib/format'

import { adminTradingQueries } from '../api/admin-trading-api'
import { useUpdateFees } from '../hooks/use-admin-trading'

/** Khớp `FeeTier.MaxBps` ở backend: 500 bps = 5%. */
const MAX_BPS = 500

type Rate = { maker: string; taker: string }
type Draft = Record<number, Rate>

function initialDraft(fees: FeeTier[]): Draft {
  return Object.fromEntries(
    fees.map((fee) => [fee.tier, { maker: String(fee.makerBps), taker: String(fee.takerBps) }]),
  )
}

/** BPS là số nguyên 0..500; trả null để chặn lưu khi ô nhập sai. */
function parseBps(value: string): number | null {
  if (!/^\d+$/.test(value.trim())) return null
  const parsed = Number(value.trim())
  return Number.isInteger(parsed) && parsed >= 0 && parsed <= MAX_BPS ? parsed : null
}

const bpsToPercent = (bps: number) => `${(bps / 100).toFixed(2)}%`

/**
 * ADX-001: sửa phí maker/taker của từng bậc VIP. Ngưỡng volume do migration seed và không sửa
 * ở đây; API chỉ nhận tier + makerBps + takerBps và ghi audit cho lần lưu.
 */
export function FeesPage() {
  const { t } = useTranslation()
  const { compactCurrency } = useFormat()
  const fees = useQuery(adminTradingQueries.fees())
  const save = useUpdateFees()

  // Đồng bộ draft khi dữ liệu server đổi (lần đầu tải hoặc sau khi lưu): giữ nguyên cách
  // "adjust state during render" mà các editor admin khác đang dùng, không cần effect.
  const [state, setState] = useState<{ data: FeeTier[]; pristine: Draft; draft: Draft } | null>(
    null,
  )
  if (fees.data && fees.data !== state?.data) {
    const pristine = initialDraft(fees.data)
    setState({ data: fees.data, pristine, draft: pristine })
  }

  const draft = useMemo(() => state?.draft ?? {}, [state])
  const invalidTiers = useMemo(
    () =>
      Object.entries(draft)
        .filter(([, rate]) => parseBps(rate.maker) === null || parseBps(rate.taker) === null)
        .map(([tier]) => Number(tier)),
    [draft],
  )

  const changed = useMemo(() => {
    if (!state) return []
    return state.data
      .map((fee) => {
        const rate = state.draft[fee.tier]
        if (!rate) return null
        const maker = parseBps(rate.maker)
        const taker = parseBps(rate.taker)
        if (maker === null || taker === null) return null
        if (maker === fee.makerBps && taker === fee.takerBps) return null
        return { tier: fee.tier, makerBps: maker, takerBps: taker }
      })
      .filter((item): item is { tier: number; makerBps: number; takerBps: number } => item !== null)
  }, [state])

  const update = (tier: number, side: keyof Rate, value: string) =>
    setState((prev) =>
      prev === null
        ? prev
        : {
            ...prev,
            draft: {
              ...prev.draft,
              [tier]: { ...(prev.draft[tier] ?? { maker: '', taker: '' }), [side]: value },
            },
          },
    )

  const onSave = () => {
    if (changed.length === 0 || invalidTiers.length > 0) return
    save.mutate(changed)
  }

  return (
    <div className="flex flex-col gap-6">
      <AdminPageHeader
        title={t('admin.fees.title')}
        subtitle={t('admin.fees.subtitle')}
        actions={
          <>
            <Button
              variant="outline"
              size="sm"
              disabled={fees.isFetching}
              onClick={() => void fees.refetch()}
            >
              <RefreshCw
                aria-hidden
                className={fees.isFetching ? 'size-4 animate-spin' : 'size-4'}
              />
              {t('admin.common.refresh')}
            </Button>
            <Button
              size="sm"
              onClick={onSave}
              disabled={save.isPending || changed.length === 0 || invalidTiers.length > 0}
            >
              {save.isPending ? t('admin.fees.saving') : t('admin.fees.save')}
            </Button>
          </>
        }
      />

      {fees.isError ? (
        <AdminErrorState error={fees.error} onRetry={() => void fees.refetch()} />
      ) : fees.isLoading ? (
        <div className="flex flex-col gap-2">
          {Array.from({ length: 6 }, (_, index) => (
            <Skeleton key={index} className="h-10 rounded-lg" />
          ))}
        </div>
      ) : fees.data && fees.data.length === 0 ? (
        <AdminDataTable>
          <TableBody>
            <TableRow className="hover:bg-transparent">
              <TableCell>
                <AdminEmptyState
                  icon={<Percent aria-hidden className="size-5 text-muted-foreground" />}
                  title={t('admin.fees.empty')}
                />
              </TableCell>
            </TableRow>
          </TableBody>
        </AdminDataTable>
      ) : (
        <>
          <p className="text-xs text-muted-foreground">{t('admin.fees.hint', { max: MAX_BPS })}</p>

          <AdminDataTable maxHeight="max-h-none">
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead className="w-24">{t('admin.fees.columns.tier')}</TableHead>
                <TableHead>{t('admin.fees.columns.threshold')}</TableHead>
                <TableHead className="w-32">{t('admin.fees.columns.maker')}</TableHead>
                <TableHead className="w-24 text-right">
                  {t('admin.fees.columns.makerPercent')}
                </TableHead>
                <TableHead className="w-32">{t('admin.fees.columns.taker')}</TableHead>
                <TableHead className="w-24 text-right">
                  {t('admin.fees.columns.takerPercent')}
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {(fees.data ?? []).map((fee) => {
                const rate = draft[fee.tier] ?? {
                  maker: String(fee.makerBps),
                  taker: String(fee.takerBps),
                }
                const maker = parseBps(rate.maker)
                const taker = parseBps(rate.taker)
                return (
                  <TableRow key={fee.tier}>
                    <TableCell className="font-medium">
                      {t('admin.common.tier', { tier: fee.tier })}
                    </TableCell>
                    <TableCell
                      className="text-muted-foreground tabular-nums"
                      title={`${fee.volumeThresholdUsd} USD`}
                    >
                      {compactCurrency(Number(fee.volumeThresholdUsd))}
                    </TableCell>
                    <TableCell>
                      <Input
                        className="h-8 font-mono tabular-nums"
                        inputMode="numeric"
                        aria-label={t('admin.fees.columns.makerAria', { tier: fee.tier })}
                        aria-invalid={maker === null ? 'true' : undefined}
                        value={rate.maker}
                        onChange={(event) => update(fee.tier, 'maker', event.target.value)}
                      />
                    </TableCell>
                    <TableCell className="text-right tabular-nums">
                      {maker === null ? '—' : bpsToPercent(maker)}
                    </TableCell>
                    <TableCell>
                      <Input
                        className="h-8 font-mono tabular-nums"
                        inputMode="numeric"
                        aria-label={t('admin.fees.columns.takerAria', { tier: fee.tier })}
                        aria-invalid={taker === null ? 'true' : undefined}
                        value={rate.taker}
                        onChange={(event) => update(fee.tier, 'taker', event.target.value)}
                      />
                    </TableCell>
                    <TableCell className="text-right tabular-nums">
                      {taker === null ? '—' : bpsToPercent(taker)}
                    </TableCell>
                  </TableRow>
                )
              })}
            </TableBody>
          </AdminDataTable>

          {invalidTiers.length > 0 ? (
            <p role="alert" className="text-sm text-destructive">
              {t('admin.fees.invalid', { max: MAX_BPS })}
            </p>
          ) : null}

          {save.isError ? (
            <p role="alert" className="text-sm text-destructive">
              {t('admin.fees.saveError', {
                message: save.error instanceof Error ? save.error.message : '',
              })}
            </p>
          ) : null}
        </>
      )}
    </div>
  )
}
