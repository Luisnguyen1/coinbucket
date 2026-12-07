import { useMemo, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { SlidersHorizontal } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogTitle,
} from '@/components/ui/dialog'
import { Label } from '@/components/ui/label'
import { TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { adminQueries } from '@/features/admin/api/admin-api'
import { useUpdateTierLimits } from '@/features/admin/hooks/use-admin-mutations'
import type { TierLimit, TierLimitItem } from '@/lib/api/types'
import { cn } from '@/lib/utils'

import { AdminDataTable, AdminEmptyState, AdminErrorState, AdminPageHeader } from '../admin-states'

/** Tier × operation matrix the API accepts. `null` caps mean unlimited. */
const TIERS = ['Tier0', 'Tier1', 'Tier2'] as const
const OPERATIONS = ['Trade', 'Deposit', 'Withdrawal'] as const
const PERIODS = ['Daily', 'Monthly'] as const
const REASON_MIN = 2
const AMOUNT_PATTERN = /^\d+(\.\d{1,2})?$/

type Tier = (typeof TIERS)[number]
type Operation = (typeof OPERATIONS)[number]
type Period = (typeof PERIODS)[number]
type Draft = Record<string, string>

/** Literal i18n keys keep `t()` typed (the label segment is not interpolated). */
const OPERATION_LABELS: Record<Operation, 'admin.kyc.limits.actions.trade' | 'admin.kyc.limits.actions.deposit' | 'admin.kyc.limits.actions.withdraw'> = {
  Trade: 'admin.kyc.limits.actions.trade',
  Deposit: 'admin.kyc.limits.actions.deposit',
  Withdrawal: 'admin.kyc.limits.actions.withdraw',
}

const limitKey = (tier: Tier, operation: Operation, period: Period) => `${tier}:${operation}:${period}`

/** Invariant string → draft text; unlimited (`null`) becomes an empty input. */
function initialDraft(limits: TierLimit[]): Draft {
  const byKey = new Map(
    limits.map((limit) => [`${limit.tier}:${limit.operation}:${limit.period}`, limit.maxAmountUsd]),
  )
  const draft: Draft = {}
  for (const tier of TIERS) {
    for (const operation of OPERATIONS) {
      for (const period of PERIODS) {
        const value = byKey.get(limitKey(tier, operation, period))
        draft[limitKey(tier, operation, period)] = value ?? ''
      }
    }
  }
  return draft
}

/** Digits with up to two decimals, or blank for unlimited. Returns `undefined` when invalid. */
function parseAmount(value: string): string | null | undefined {
  const trimmed = value.trim()
  if (trimmed === '') return null
  return AMOUNT_PATTERN.test(trimmed) ? trimmed : undefined
}

/** `null` (unlimited) sorts above every finite cap for monotonicity comparisons. */
function capRank(value: string | null): number {
  return value === null ? Number.POSITIVE_INFINITY : Number(value)
}

/**
 * Tier × operation × period matrix editor over GET/PUT /api/admin/kyc/limits.
 * Every save carries a mandatory reason; monotonic tiers and monthly ≥ daily are enforced
 * client-side before the API's authoritative check runs.
 */
export function LimitsEditorPage() {
  const { t } = useTranslation()
  const limits = useQuery(adminQueries.kycLimits())
  const save = useUpdateTierLimits()

  // Draft state syncs with the query cache during render (the React-blessed pattern for
  // "reset when a prop changes"): every new server list re-seeds the editor exactly once,
  // which also discards the draft right after a save round-trips through the cache.
  const [state, setState] = useState<{ data: TierLimit[]; pristine: Draft; draft: Draft } | null>(
    null,
  )
  if (limits.data && limits.data !== state?.data) {
    const pristine = initialDraft(limits.data)
    setState({ data: limits.data, pristine, draft: pristine })
  }
  const draft = useMemo(() => state?.draft ?? {}, [state])

  const invalidKeys = useMemo(
    () => Object.keys(draft).filter((key) => parseAmount(draft[key] ?? '') === undefined),
    [draft],
  )

  const changedKeys = useMemo(
    () =>
      state === null
        ? []
        : Object.keys(state.draft).filter((key) => (draft[key] ?? '') !== state.pristine[key]),
    [state, draft],
  )

  const hasChanges = changedKeys.length > 0

  const monotonicKeys = useMemo(() => {
    const bad = new Set<string>()
    for (const operation of OPERATIONS) {
      for (const period of PERIODS) {
        for (let index = 1; index < TIERS.length; index += 1) {
          const lowerTier = TIERS[index - 1]!
          const higherTier = TIERS[index]!
          const lower = parseAmount(draft[limitKey(lowerTier, operation, period)] ?? '')
          const higher = parseAmount(draft[limitKey(higherTier, operation, period)] ?? '')
          if (lower === undefined || higher === undefined) continue
          if (capRank(higher) < capRank(lower)) {
            bad.add(limitKey(higherTier, operation, period))
          }
        }
      }
    }
    return bad
  }, [draft])

  const monthlyKeys = useMemo(() => {
    const bad = new Set<string>()
    for (const tier of TIERS) {
      for (const operation of OPERATIONS) {
        const daily = parseAmount(draft[limitKey(tier, operation, 'Daily')] ?? '')
        const monthly = parseAmount(draft[limitKey(tier, operation, 'Monthly')] ?? '')
        if (daily === undefined || monthly === undefined) continue
        if (capRank(monthly) < capRank(daily)) {
          bad.add(limitKey(tier, operation, 'Monthly'))
        }
      }
    }
    return bad
  }, [draft])

  const blocked = invalidKeys.length > 0 || monotonicKeys.size > 0 || monthlyKeys.size > 0

  const [reasonOpen, setReasonOpen] = useState(false)
  const [reason, setReason] = useState('')
  const [reasonTouched, setReasonTouched] = useState(false)
  const reasonValid = reason.trim().length >= REASON_MIN

  const update = (key: string, value: string) =>
    setState((prev) => (prev === null ? prev : { ...prev, draft: { ...prev.draft, [key]: value } }))

  const onConfirm = () => {
    setReasonTouched(true)
    if (!reasonValid || blocked || !hasChanges) return
    const items: TierLimitItem[] = changedKeys.map((key) => {
      const [tier, operation, period] = key.split(':') as [Tier, Operation, Period]
      return {
        tier,
        operation,
        period,
        maxAmountUsd: parseAmount(draft[key] ?? '') ?? null,
      }
    })
    save.mutate(
      { limits: items, reason: reason.trim() },
      {
        onSuccess: () => {
          setReasonOpen(false)
          setReason('')
          setReasonTouched(false)
        },
      },
    )
  }

  return (
    <div className="flex flex-col gap-6">
      <AdminPageHeader
        title={t('admin.kyc.limits.title')}
        subtitle={t('admin.kyc.limits.subtitle')}
        actions={
          <Button
            size="sm"
            onClick={() => {
              setReasonTouched(false)
              setReasonOpen(true)
            }}
            disabled={save.isPending || !hasChanges || blocked}
          >
            {save.isPending ? t('admin.kyc.limits.saving') : t('admin.kyc.limits.save')}
          </Button>
        }
      />

      {limits.isError ? (
        <AdminErrorState error={limits.error} onRetry={() => void limits.refetch()} />
      ) : limits.isLoading ? (
        <div className="rounded-xl border bg-card" aria-hidden>
          <div className="flex flex-col divide-y">
            {Array.from({ length: 9 }, (_, i) => (
              <div key={i} className="flex items-center gap-4 px-4 py-2">
                <div className="skeleton-shimmer h-4 w-28 rounded bg-muted" />
                <div className="min-w-0 flex-1" />
                <div className="skeleton-shimmer h-8 w-32 rounded bg-muted" />
                <div className="skeleton-shimmer h-8 w-32 rounded bg-muted" />
              </div>
            ))}
          </div>
        </div>
      ) : limits.data && limits.data.length === 0 ? (
        <AdminDataTable>
          <TableBody>
            <TableRow className="hover:bg-transparent">
              <TableCell>
                <AdminEmptyState
                  icon={<SlidersHorizontal aria-hidden className="size-5 text-muted-foreground" />}
                  title={t('admin.kyc.limits.empty')}
                />
              </TableCell>
            </TableRow>
          </TableBody>
        </AdminDataTable>
      ) : (
        <>
          <AdminDataTable maxHeight="max-h-none">
            <TableHeader>
              <TableRow className="hover:bg-transparent">
                <TableHead>{t('admin.kyc.limits.action')}</TableHead>
                <TableHead className="w-20">{t('admin.kyc.queue.columns.tier')}</TableHead>
                <TableHead className="w-44 text-right">{t('admin.kyc.limits.daily')}</TableHead>
                <TableHead className="w-44 text-right">{t('admin.kyc.limits.monthly')}</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {TIERS.flatMap((tier, tierIndex) => [
                <TableRow key={`tier-header-${tier}`} className="hover:bg-transparent">
                  <TableCell
                    colSpan={4}
                    className="h-9 bg-muted/40 text-xs font-medium tracking-wide uppercase text-muted-foreground"
                  >
                    {t('admin.kyc.limits.tierLabel', { tier: tierIndex })}
                  </TableCell>
                </TableRow>,
                ...OPERATIONS.map((operation) => (
                  <LimitRow
                    key={limitKey(tier, operation, 'Daily')}
                    tier={tier}
                    tierIndex={tierIndex}
                    operation={operation}
                    draft={draft}
                    invalidKeys={invalidKeys}
                    monotonicKeys={monotonicKeys}
                    monthlyKeys={monthlyKeys}
                    changedKeys={changedKeys}
                    onChange={update}
                  />
                )),
              ])}
            </TableBody>
          </AdminDataTable>
          {invalidKeys.length > 0 ? (
            <p role="alert" className="text-sm text-destructive">
              {t('admin.kyc.limits.formatError')}
            </p>
          ) : null}
          {monotonicKeys.size > 0 ? (
            <p role="alert" className="text-sm text-destructive">
              {t('admin.kyc.limits.monotonicError')}
            </p>
          ) : null}
          {monthlyKeys.size > 0 ? (
            <p role="alert" className="text-sm text-destructive">
              {t('admin.kyc.limits.monthlyError')}
            </p>
          ) : null}
          {save.isError ? (
            <p role="alert" className="text-sm text-destructive">
              {t('admin.kyc.limits.saveError', {
                message: save.error instanceof Error ? save.error.message : '',
              })}
            </p>
          ) : null}
        </>
      )}

      <Dialog open={reasonOpen} onOpenChange={setReasonOpen}>
        <DialogContent>
          <DialogTitle>{t('admin.kyc.limits.reasonTitle')}</DialogTitle>
          <DialogDescription>{t('admin.kyc.limits.subtitle')}</DialogDescription>
          <div className="flex flex-col gap-1.5">
            <Label htmlFor="limit-change-reason">{t('admin.kyc.limits.reasonLabel')}</Label>
            <textarea
              id="limit-change-reason"
              rows={3}
              value={reason}
              onChange={(event) => setReason(event.target.value)}
              onBlur={() => setReasonTouched(true)}
              placeholder={t('admin.kyc.limits.reasonPlaceholder')}
              aria-invalid={(reasonTouched && !reasonValid) || undefined}
              className={cn(
                'w-full resize-none rounded-md border border-input bg-transparent px-3 py-2 text-sm shadow-xs transition-[color,box-shadow] outline-none',
                'focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50',
                reasonTouched && !reasonValid && 'border-destructive',
              )}
            />
            {reasonTouched && !reasonValid ? (
              <p role="alert" className="text-xs text-destructive">
                {t('admin.kyc.limits.reasonRequired')}
              </p>
            ) : null}
          </div>
          <DialogFooter>
            <Button variant="outline" onClick={() => setReasonOpen(false)} disabled={save.isPending}>
              {t('admin.kyc.limits.cancel')}
            </Button>
            <Button onClick={onConfirm} disabled={save.isPending || !reasonValid}>
              {save.isPending ? t('admin.kyc.limits.saving') : t('admin.kyc.limits.confirm')}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  )
}

function LimitRow({
  tier,
  tierIndex,
  operation,
  draft,
  invalidKeys,
  monotonicKeys,
  monthlyKeys,
  changedKeys,
  onChange,
}: {
  tier: Tier
  tierIndex: number
  operation: Operation
  draft: Draft
  invalidKeys: string[]
  monotonicKeys: Set<string>
  monthlyKeys: Set<string>
  changedKeys: string[]
  onChange: (key: string, value: string) => void
}) {
  const { t } = useTranslation()

  const input = (period: Period, label: string) => {
    const key = limitKey(tier, operation, period)
    const invalid =
      invalidKeys.includes(key) || monotonicKeys.has(key) || monthlyKeys.has(key)
    const changed = changedKeys.includes(key)
    return (
      <TableCell className="text-right">
        <label className="sr-only" htmlFor={`limit-${key}`}>
          {`${label} — ${t(OPERATION_LABELS[operation])} — ${t('admin.kyc.limits.tierLabel', { tier: tierIndex })}`}
        </label>
        <div className="flex items-center justify-end gap-1.5">
          {changed ? (
            <span className="size-1.5 rounded-full bg-primary" aria-label={t('admin.kyc.limits.changed')} />
          ) : null}
          <input
            id={`limit-${key}`}
            type="text"
            inputMode="decimal"
            placeholder={t('admin.kyc.limits.unlimitedHint')}
            value={draft[key] ?? ''}
            aria-invalid={invalid || undefined}
            onChange={(event) => onChange(key, event.target.value)}
            className={cn(
              'h-8 w-32 rounded-md border border-input bg-transparent px-2.5 text-right font-medium tabular-nums shadow-xs transition-[color,box-shadow] outline-none',
              'focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50',
              invalid && 'border-destructive text-destructive focus-visible:border-destructive',
            )}
          />
        </div>
      </TableCell>
    )
  }

  return (
    <TableRow>
      <TableCell>{t(OPERATION_LABELS[operation])}</TableCell>
      <TableCell className="text-muted-foreground tabular-nums">
        {t('admin.common.tier', { tier: tierIndex })}
      </TableCell>
      {input('Daily', t('admin.kyc.limits.daily'))}
      {input('Monthly', t('admin.kyc.limits.monthly'))}
    </TableRow>
  )
}
