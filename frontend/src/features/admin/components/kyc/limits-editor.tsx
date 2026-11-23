import { useMemo, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { SlidersHorizontal } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { adminQueries, type KycLimit } from '@/features/admin/api/admin-api'
import { useUpdateKycLimits } from '@/features/admin/hooks/use-admin-mutations'
import { cn } from '@/lib/utils'

import { AdminDataTable, AdminEmptyState, AdminErrorState, AdminPageHeader } from '../admin-states'

/** The full tier × action matrix the API accepts (tiers 0–2; 0 blocks the action). */
const TIERS = [0, 1, 2] as const
const ACTIONS = ['trade', 'deposit', 'withdraw'] as const
const PERIODS = ['daily', 'monthly'] as const

type Action = (typeof ACTIONS)[number]
type Period = (typeof PERIODS)[number]
type Draft = Record<string, string>

const limitKey = (tier: number, action: Action, period: Period) => `${tier}:${action}:${period}`

function initialDraft(limits: KycLimit[]): Draft {
  const byKey = new Map(
    limits.map((limit) => [`${limit.tier}:${limit.action}:${limit.period}`, limit.limitUsd]),
  )
  const draft: Draft = {}
  for (const tier of TIERS) {
    for (const action of ACTIONS) {
      for (const period of PERIODS) {
        const value = byKey.get(limitKey(tier, action, period))
        draft[limitKey(tier, action, period)] = value !== undefined ? String(value) : '0'
      }
    }
  }
  return draft
}

/** Whole dollars or decimals, never negative — mirrors the API's GreaterThanOrEqualTo(0). */
function parseLimitUsd(value: string): number | null {
  if (!/^\d+(\.\d+)?$/.test(value.trim())) return null
  const parsed = Number(value.trim())
  return Number.isFinite(parsed) && parsed >= 0 ? parsed : null
}

/** Tier × action × period matrix editor over GET/PUT /api/kyc/admin/limits. */
export function LimitsEditorPage() {
  const { t } = useTranslation()
  const limits = useQuery(adminQueries.kycLimits())
  const save = useUpdateKycLimits()

  // Draft state syncs with the query cache during render (the React-blessed pattern for
  // "reset when a prop changes"): every new server list re-seeds the editor exactly once,
  // which also discards the draft right after a save round-trips through the cache.
  const [state, setState] = useState<{ data: KycLimit[]; pristine: Draft; draft: Draft } | null>(
    null,
  )
  if (limits.data && limits.data !== state?.data) {
    const pristine = initialDraft(limits.data)
    setState({ data: limits.data, pristine, draft: pristine })
  }
  const draft = useMemo(() => state?.draft ?? {}, [state])

  const invalidKeys = useMemo(
    () => Object.keys(draft).filter((key) => parseLimitUsd(draft[key] ?? '') === null),
    [draft],
  )
  const hasChanges =
    state !== null &&
    Object.keys(state.draft).some((key) => (draft[key] ?? '') !== state.pristine[key])

  const update = (key: string, value: string) =>
    setState((prev) => (prev === null ? prev : { ...prev, draft: { ...prev.draft, [key]: value } }))

  const onSave = () => {
    if (invalidKeys.length > 0 || !hasChanges) return
    const items = TIERS.flatMap((tier) =>
      ACTIONS.flatMap((action) =>
        PERIODS.map((period) => ({
          tier,
          action,
          period,
          limitUsd: parseLimitUsd(draft[limitKey(tier, action, period)] ?? '0') ?? 0,
        })),
      ),
    )
    save.mutate(items)
  }

  return (
    <div className="flex flex-col gap-6">
      <AdminPageHeader
        title={t('admin.kyc.limits.title')}
        subtitle={t('admin.kyc.limits.subtitle')}
        actions={
          <Button
            size="sm"
            onClick={onSave}
            disabled={save.isPending || !hasChanges || invalidKeys.length > 0}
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
                <TableHead className="w-40 text-right">{t('admin.kyc.limits.daily')}</TableHead>
                <TableHead className="w-40 text-right">{t('admin.kyc.limits.monthly')}</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {TIERS.flatMap((tier) => [
                <TableRow key={`tier-header-${tier}`} className="hover:bg-transparent">
                  <TableCell
                    colSpan={4}
                    className="h-9 bg-muted/40 text-xs font-medium tracking-wide uppercase text-muted-foreground"
                  >
                    {t('admin.common.tier', { tier })}
                  </TableCell>
                </TableRow>,
                ...ACTIONS.map((action) => (
                  <LimitRow
                    key={limitKey(tier, action, 'daily')}
                    tier={tier}
                    action={action}
                    draft={draft}
                    invalidKeys={invalidKeys}
                    onChange={update}
                  />
                )),
              ])}
            </TableBody>
          </AdminDataTable>
          {invalidKeys.length > 0 ? (
            <p role="alert" className="text-sm text-destructive">
              {t('admin.kyc.limits.invalid')}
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
    </div>
  )
}

function LimitRow({
  tier,
  action,
  draft,
  invalidKeys,
  onChange,
}: {
  tier: number
  action: Action
  draft: Draft
  invalidKeys: string[]
  onChange: (key: string, value: string) => void
}) {
  const { t } = useTranslation()

  const input = (period: Period, label: string) => {
    const key = limitKey(tier, action, period)
    const invalid = invalidKeys.includes(key)
    return (
      <TableCell className="text-right">
        <label className="sr-only" htmlFor={`limit-${key}`}>
          {`${label} — ${t(`admin.kyc.limits.actions.${action}`)} — ${t('admin.common.tier', { tier })}`}
        </label>
        <input
          id={`limit-${key}`}
          type="text"
          inputMode="decimal"
          value={draft[key] ?? ''}
          aria-invalid={invalid || undefined}
          onChange={(event) => onChange(key, event.target.value)}
          className={cn(
            'h-8 w-32 rounded-md border border-input bg-transparent px-2.5 text-right font-medium tabular-nums shadow-xs transition-[color,box-shadow] outline-none',
            'focus-visible:border-ring focus-visible:ring-[3px] focus-visible:ring-ring/50',
            invalid && 'border-destructive text-destructive focus-visible:border-destructive',
          )}
        />
      </TableCell>
    )
  }

  return (
    <TableRow>
      <TableCell>{t(`admin.kyc.limits.actions.${action}`)}</TableCell>
      <TableCell className="text-muted-foreground tabular-nums">
        {t('admin.common.tier', { tier })}
      </TableCell>
      {input('daily', t('admin.kyc.limits.daily'))}
      {input('monthly', t('admin.kyc.limits.monthly'))}
    </TableRow>
  )
}
