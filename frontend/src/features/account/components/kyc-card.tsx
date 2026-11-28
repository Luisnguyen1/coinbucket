import {
  Check,
  CircleDashed,
  FileX2,
  IdCard,
  Loader2,
  ShieldAlert,
  UserSearch,
  type LucideIcon,
} from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { RadioGroup, RadioGroupItem } from '@/components/ui/radio-group'
import { Skeleton } from '@/components/ui/skeleton'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import type { KycProfile, KycStatus } from '@/lib/api/types'
import { ApiError } from '@/lib/api/client'
import { useFormat } from '@/lib/format'

import { useKycProfile, useSubmitKyc } from '../hooks/use-kyc'

const KYC_STATUSES = ['none', 'pending', 'in_review', 'approved', 'rejected', 'expired'] as const

function isKycStatus(value: string): value is KycStatus {
  return (KYC_STATUSES as readonly string[]).includes(value)
}

/** Status key + icon for the linear part of the flow (terminal states render as alerts). */
const FLOW_STEPS = [
  { status: 'none', key: 'account.kyc.status.none', icon: CircleDashed },
  { status: 'pending', key: 'account.kyc.status.pending', icon: Loader2 },
  { status: 'in_review', key: 'account.kyc.status.in_review', icon: UserSearch },
  { status: 'approved', key: 'account.kyc.status.approved', icon: Check },
] as const satisfies { status: KycStatus; key: string; icon: LucideIcon }[]

const TIER_ROWS = [
  { tier: 0, key: 'account.kyc.tiers.level0' },
  { tier: 1, key: 'account.kyc.tiers.level1' },
  { tier: 2, key: 'account.kyc.tiers.level2' },
] as const satisfies { tier: number; key: string }[]

const STATUS_KEY = {
  none: 'account.kyc.status.none',
  pending: 'account.kyc.status.pending',
  in_review: 'account.kyc.status.in_review',
  approved: 'account.kyc.status.approved',
  rejected: 'account.kyc.status.rejected',
  expired: 'account.kyc.status.expired',
} as const satisfies Record<KycStatus, string>

/** Where the profile sits on the None → Pending → InReview → Approved rail. */
function stepIndexOf(status: KycStatus): number {
  const index = FLOW_STEPS.findIndex((step) => step.status === status)
  return index === -1 ? 0 : index
}

/**
 * KYC status + submission. The provider is Simulated in this environment, so the flow is
 * presented as an honest informational stepper and the submit call is real (POST /api/kyc/submit).
 * The tier table describes what each tier verifies — no invented limits (no user-facing limits
 * endpoint exists; /api/kyc/admin/limits is staff-only).
 */
export function KycCard() {
  const { t } = useTranslation()
  const profile = useKycProfile()
  const submit = useSubmitKyc()
  const [tier, setTier] = useState(1)

  const onSubmit = () => {
    submit.mutate(tier, {
      onSuccess: () => toast.success(t('account.kyc.submittedToast')),
      onError: (error) =>
        toast.error(error instanceof ApiError ? error.message : t('account.kyc.submitFailed')),
    })
  }

  return (
    <div className="flex flex-col gap-6">
      <Card>
        <CardHeader>
          <CardTitle>{t('account.kyc.title')}</CardTitle>
          <CardDescription>{t('account.kyc.description')}</CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-6">
          {profile.isError ? (
            <p className="py-6 text-center text-sm text-destructive">
              {t('account.common.loadError', { message: profile.error.message })}
            </p>
          ) : profile.isLoading || !profile.data ? (
            <div className="flex flex-col gap-3">
              <Skeleton className="h-6 w-40" />
              <Skeleton className="h-16 w-full" />
            </div>
          ) : (
            <KycStatusPanel profile={profile.data} />
          )}

          {profile.data && (
            <SubmitPanel
              status={isKycStatus(profile.data.status) ? profile.data.status : 'none'}
              tier={tier}
              onTierChange={setTier}
              submitting={submit.isPending}
              onSubmit={onSubmit}
            />
          )}
        </CardContent>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle>{t('account.kyc.tiers.title')}</CardTitle>
          <CardDescription>{t('account.kyc.tiers.description')}</CardDescription>
        </CardHeader>
        <CardContent>
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>{t('account.kyc.tiers.tier')}</TableHead>
                <TableHead>{t('account.kyc.tiers.verifies')}</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {TIER_ROWS.map(({ tier: tierLevel, key }) => (
                <TableRow key={tierLevel}>
                  <TableCell className="font-medium">
                    {t('account.kyc.tierName', { tier: tierLevel })}
                  </TableCell>
                  <TableCell className="text-muted-foreground">{t(key)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </div>
  )
}

function KycStatusPanel({ profile }: { profile: KycProfile }) {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const status: KycStatus = isKycStatus(profile.status) ? profile.status : 'none'
  const active = stepIndexOf(status)

  return (
    <div className="flex flex-col gap-4">
      <div className="flex flex-wrap items-center gap-3">
        <span className="text-sm font-medium">{t('account.kyc.currentTier')}</span>
        <Badge variant={status === 'approved' ? 'up' : 'secondary'}>
          {t('account.kyc.tierName', { tier: profile.tier })}
        </Badge>
        <span className="text-sm text-muted-foreground">{t(STATUS_KEY[status])}</span>
        {profile.submittedAt && (
          <span className="ml-auto hidden text-xs text-muted-foreground sm:inline">
            {t('account.kyc.submittedAt', { time: dateTime(profile.submittedAt) })}
          </span>
        )}
      </div>

      {status === 'rejected' ? (
        <Alert variant="destructive">
          <FileX2 aria-hidden />
          <AlertTitle>{t('account.kyc.status.rejected')}</AlertTitle>
          <AlertDescription>
            <p>{profile.rejectionReason ?? t('account.kyc.rejectedDefaultReason')}</p>
            <p>{t('account.kyc.rejectedGuidance')}</p>
          </AlertDescription>
        </Alert>
      ) : status === 'expired' ? (
        <Alert variant="warning">
          <ShieldAlert aria-hidden />
          <AlertTitle>{t('account.kyc.status.expired')}</AlertTitle>
          <AlertDescription>
            <p>{t('account.kyc.expiredGuidance')}</p>
          </AlertDescription>
        </Alert>
      ) : (
        <ol className="grid gap-4 sm:grid-cols-4 sm:gap-0">
          {FLOW_STEPS.map((step, index) => {
            const done = index < active || status === 'approved'
            const current = index === active && status !== 'approved'
            const last = index === FLOW_STEPS.length - 1
            const Icon = step.icon
            return (
              <li
                key={step.status}
                className="relative flex gap-3 sm:flex-col sm:items-center sm:gap-2 sm:text-center"
              >
                {/* Connector line to the next step: filled behind completed stages */}
                {!last && (
                  <span
                    aria-hidden
                    className={
                      'absolute top-8 -bottom-4 left-[15px] w-0.5 rounded-full sm:top-4 sm:bottom-auto sm:left-[calc(50%+1rem)] sm:h-0.5 sm:w-[calc(100%-2rem)] ' +
                      (index < active || status === 'approved' ? 'bg-primary' : 'bg-border')
                    }
                  />
                )}
                <span
                  aria-hidden
                  className={
                    'relative z-10 flex size-8 shrink-0 items-center justify-center rounded-full border text-sm font-semibold tabular-nums ' +
                    (done
                      ? 'border-transparent bg-primary text-primary-foreground'
                      : current
                        ? 'border-primary text-primary ring-4 ring-primary/15'
                        : 'border-border bg-card text-muted-foreground')
                  }
                >
                  {done ? <Check aria-hidden className="size-4" /> : index + 1}
                </span>
                <span className="flex flex-col gap-0.5 pt-1 sm:items-center sm:pt-0">
                  <span
                    className={
                      'text-sm ' +
                      (current
                        ? 'font-semibold text-foreground'
                        : done
                          ? 'font-medium'
                          : 'text-muted-foreground')
                    }
                  >
                    {t(step.key)}
                  </span>
                  {current && (
                    <span className="inline-flex items-center gap-1 text-xs text-muted-foreground">
                      <Icon
                        aria-hidden
                        className={
                          'size-3.5 ' +
                          (step.status === 'pending'
                            ? 'animate-spin text-primary motion-reduce:animate-none'
                            : 'text-primary')
                        }
                      />
                      {t(STATUS_KEY[step.status])}
                    </span>
                  )}
                </span>
              </li>
            )
          })}
        </ol>
      )}
      {(status === 'rejected' || status === 'expired') && profile.decidedAt && (
        <p className="text-xs text-muted-foreground">
          {t('account.kyc.decidedAt', { time: dateTime(profile.decidedAt) })}
        </p>
      )}
    </div>
  )
}

function SubmitPanel({
  status,
  tier,
  onTierChange,
  submitting,
  onSubmit,
}: {
  status: KycStatus
  tier: number
  onTierChange: (tier: number) => void
  submitting: boolean
  onSubmit: () => void
}) {
  const { t } = useTranslation()
  const busy = status === 'pending' || status === 'in_review'

  return (
    <div className="flex flex-col gap-4 border-t pt-5">
      <div className="flex flex-col gap-1.5">
        <h3 className="text-sm font-medium">{t('account.kyc.submit.title')}</h3>
        <p className="text-sm text-muted-foreground">{t('account.kyc.submit.description')}</p>
      </div>
      <ol className="flex flex-col gap-1.5 text-sm text-muted-foreground">
        <li>1. {t('account.kyc.submit.step1')}</li>
        <li>2. {t('account.kyc.submit.step2')}</li>
        <li>3. {t('account.kyc.submit.step3')}</li>
      </ol>
      <fieldset className="grid max-w-md gap-2.5" disabled={busy}>
        <legend className="mb-1.5 text-sm font-medium">{t('account.kyc.submit.tierLabel')}</legend>
        <RadioGroup
          value={String(tier)}
          onValueChange={(value) => onTierChange(Number(value))}
          className="grid gap-2.5"
        >
          {[1, 2].map((option) => (
            <label
              key={option}
              className="flex items-start gap-2.5 rounded-lg border px-3 py-2.5 text-sm transition-colors has-[button[data-state=checked]]:border-primary/50"
            >
              <RadioGroupItem value={String(option)} className="mt-0.5" />
              <span className="flex flex-col gap-0.5">
                <span className="font-medium">{t('account.kyc.tierName', { tier: option })}</span>
                <span className="text-xs text-muted-foreground">
                  {t(option === 1 ? 'account.kyc.tiers.level1' : 'account.kyc.tiers.level2')}
                </span>
              </span>
            </label>
          ))}
        </RadioGroup>
      </fieldset>
      <div className="flex items-center gap-3">
        <Button onClick={onSubmit} disabled={submitting || busy}>
          <IdCard aria-hidden className="size-4" />
          {submitting ? t('account.common.submitting') : t('account.kyc.submit.action')}
        </Button>
        {busy && (
          <p className="flex items-center gap-1.5 text-xs text-muted-foreground">
            <Loader2 aria-hidden className="size-3.5 animate-spin" />
            {t('account.kyc.submit.busy')}
          </p>
        )}
      </div>
    </div>
  )
}
