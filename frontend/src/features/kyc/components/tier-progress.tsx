import { AlertCircle, Check, CheckCircle2, Clock, FileX2, IdCard, Loader2, Mail, MapPin, Shield, ShieldAlert, UserSearch } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { emailVerificationApi } from '@/features/account/api/account-api'
import { useAuth } from '@/features/auth/hooks/use-auth'
import { ApiError } from '@/lib/api/client'
import { useFormat } from '@/lib/format'

import { REJECT_LABEL_TEXT, type RejectLabelKey } from '../lib/reject-labels'

type Status =
  | 'none'
  | 'initiated'
  | 'pending'
  | 'in_review'
  | 'approved'
  | 'rejected'
  | 'expired'
  | 'resubmission_requested'
  | undefined

const RESEND_COOLDOWN_SECONDS = 60

export function TierProgress({
  currentTier,
  verificationStatus,
  nextTier,
  emailVerified,
  providerComment,
  rejectLabels = [],
  submittedAt,
  decidedAt,
  tierExpiresAt,
  reverificationRequired = false,
  canStart,
  startPending,
  onStartVerification,
}: {
  currentTier: 0 | 1 | 2
  verificationStatus: Status
  nextTier?: 1 | 2
  emailVerified: boolean
  providerComment?: string
  rejectLabels?: readonly string[]
  submittedAt?: string
  decidedAt?: string
  tierExpiresAt?: string
  reverificationRequired?: boolean
  canStart: boolean
  startPending: boolean
  onStartVerification: (targetTier: 1 | 2) => void
}) {
  const { t } = useTranslation()
  const { dateTime } = useFormat()
  const { user } = useAuth()
  const active = verificationStatus === 'initiated' || verificationStatus === 'pending' || verificationStatus === 'in_review'
  const [cooldown, setCooldown] = useState(0)
  const [sending, setSending] = useState(false)

  useEffect(() => {
    if (cooldown <= 0) return
    const timer = window.setInterval(() => setCooldown((left) => Math.max(0, left - 1)), 1_000)
    return () => window.clearInterval(timer)
  }, [cooldown])

  const resend = async () => {
    if (!user?.email || sending || cooldown > 0) return
    setSending(true)
    try {
      await emailVerificationApi.resend(user.email)
      setCooldown(RESEND_COOLDOWN_SECONDS)
      toast.success(t('account.verifyEmail.resent'))
    } catch (cause) {
      toast.error(
        cause instanceof ApiError && cause.status === 400 ? cause.message : t('account.verifyEmail.resendFailed'),
      )
    } finally {
      setSending(false)
    }
  }

  const tiers = [
    { tier: 0 as const, icon: Mail, label: t('account.kyc.tierName', { tier: 0 }), desc: t('account.kyc.tiers.level0'), reached: currentTier >= 1 || emailVerified },
    { tier: 1 as const, icon: IdCard, label: t('account.kyc.tierName', { tier: 1 }), desc: t('account.kyc.tiers.level1'), reached: currentTier >= 1 },
    { tier: 2 as const, icon: MapPin, label: t('account.kyc.tierName', { tier: 2 }), desc: t('account.kyc.tiers.level2'), reached: currentTier >= 2 },
  ] as const

  const badgeVariant =
    verificationStatus === 'approved' ? 'success' : verificationStatus === 'rejected' ? 'destructive' : verificationStatus === 'expired' ? 'warning' : 'secondary'

  const StatusIcon =
    verificationStatus === 'approved'
      ? CheckCircle2
      : verificationStatus === 'rejected'
        ? AlertCircle
        : verificationStatus === 'expired'
          ? ShieldAlert
          : verificationStatus === 'resubmission_requested'
            ? FileX2
            : verificationStatus === 'in_review'
              ? UserSearch
              : verificationStatus === 'pending'
                ? Loader2
                : Clock

  const titleKey =
    verificationStatus === 'pending' || verificationStatus === 'initiated'
      ? 'account.kyc.statusCard.pending.title'
      : verificationStatus === 'in_review'
        ? 'account.kyc.statusCard.inReview.title'
        : verificationStatus === 'approved'
          ? 'account.kyc.statusCard.approved.title'
          : verificationStatus === 'rejected'
            ? 'account.kyc.statusCard.rejected.title'
            : verificationStatus === 'expired'
              ? 'account.kyc.statusCard.expired.title'
              : verificationStatus === 'resubmission_requested'
                ? 'account.kyc.statusCard.resubmission.title'
                : 'account.kyc.statusCard.none.title'

  const messageKey =
    verificationStatus === 'pending' || verificationStatus === 'initiated'
      ? 'account.kyc.statusCard.pending.message'
      : verificationStatus === 'in_review'
        ? 'account.kyc.statusCard.inReview.message'
        : verificationStatus === 'approved'
          ? 'account.kyc.statusCard.approved.message'
          : verificationStatus === 'rejected'
            ? 'account.kyc.statusCard.rejected.message'
            : verificationStatus === 'expired'
              ? 'account.kyc.statusCard.expired.message'
              : verificationStatus === 'resubmission_requested'
                ? 'account.kyc.statusCard.resubmission.message'
                : 'account.kyc.statusCard.none.message'

  const statusLabelKey =
    verificationStatus === 'pending' || verificationStatus === 'initiated'
      ? 'account.kyc.statusCard.status.pending'
      : verificationStatus === 'in_review'
        ? 'account.kyc.statusCard.status.in_review'
        : verificationStatus === 'approved'
          ? 'account.kyc.statusCard.status.approved'
          : verificationStatus === 'rejected'
            ? 'account.kyc.statusCard.status.rejected'
            : verificationStatus === 'expired'
              ? 'account.kyc.statusCard.status.expired'
              : 'account.kyc.statusCard.status.none'

  const showAction = canStart && !!nextTier && (verificationStatus === undefined || verificationStatus === 'none' || verificationStatus === 'rejected' || verificationStatus === 'expired' || verificationStatus === 'resubmission_requested' || verificationStatus === 'approved')
  const reverificationTier = reverificationRequired && (currentTier === 1 || currentTier === 2) ? currentTier : undefined

  return (
    <Card className="overflow-hidden">
      <CardHeader className="border-b bg-muted/20">
        <div className="flex flex-col gap-2 sm:flex-row sm:items-start sm:justify-between">
          <div>
            <CardTitle>{t('account.kyc.tiers.title')}</CardTitle>
            <CardDescription>{t('account.kyc.tiers.description')}</CardDescription>
          </div>
          {verificationStatus && verificationStatus !== 'none' && <Badge variant={badgeVariant}>{t(statusLabelKey)}</Badge>}
        </div>
      </CardHeader>
      <CardContent className="p-0">
        {reverificationRequired && reverificationTier && (
          <div className="m-5 mb-0 flex flex-col gap-3 rounded-lg border border-warning/40 bg-warning/10 p-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="min-w-0">
              <p className="font-medium">{t('account.kyc.reverify.bannerTitle')}</p>
              <p className="text-sm text-muted-foreground">
                {t('account.kyc.reverify.bannerBody', {
                  date: tierExpiresAt ? dateTime(tierExpiresAt) : '',
                })}
              </p>
            </div>
            <Button
              size="sm"
              variant="outline"
              disabled={startPending || !canStart}
              onClick={() => onStartVerification(reverificationTier)}
            >
              {startPending ? t('account.kyc.startCard.starting') : t('account.kyc.reverify.action')}
            </Button>
          </div>
        )}
        <ol className="grid divide-y sm:grid-cols-3 sm:divide-x sm:divide-y-0">
          {tiers.map(({ tier, icon: Icon, label, desc, reached }) => {
            const processing = active && nextTier === tier && !reached
            const actionable = showAction && nextTier === tier
            return (
              <li key={tier} className="flex flex-col gap-3 p-5">
                <div className="flex items-center gap-3">
                  <span
                    className={`flex size-10 items-center justify-center rounded-full border text-sm transition-colors ${
                      reached
                        ? 'border-transparent bg-primary text-primary-foreground'
                        : processing || actionable
                          ? 'border-primary/40 bg-primary/10 text-primary ring-4 ring-primary/10'
                          : 'border-border bg-background text-muted-foreground'
                    }`}
                  >
                    {reached ? <Check aria-hidden className="size-4" /> : <Icon aria-hidden className="size-4" />}
                  </span>
                  <div className="min-w-0">
                    <p className={`text-sm font-medium ${reached || processing || actionable ? 'text-foreground' : 'text-muted-foreground'}`}>{label}</p>
                    <div className="mt-1 flex items-center gap-2">
                      {reached && <Badge variant="success">{t('account.kyc.statusCard.status.approved')}</Badge>}
                      {processing && (
                        <span className="inline-flex items-center gap-1 text-xs text-primary">
                          <Loader2 aria-hidden className="size-3 animate-spin" />
                          {t('account.kyc.status.pending')}
                        </span>
                      )}
                      {actionable && !processing && <Badge variant="outline">{t('account.kyc.submit.tierLabel')}</Badge>}
                    </div>
                  </div>
                </div>
                <p className="text-xs leading-relaxed text-muted-foreground">{desc}</p>

                {tier === 0 && !emailVerified && (
                  <div className="mt-auto rounded-lg border border-primary/20 bg-primary/5 p-3">
                    <p className="text-xs text-muted-foreground">{t('account.kyc.tiers.emailRequiredHint')}</p>
                    <Button size="sm" variant="outline" className="mt-2 w-full" disabled={sending || cooldown > 0 || !user?.email} onClick={() => void resend()}>
                      <Shield aria-hidden className="size-3.5" />
                      {sending ? t('account.verifyEmail.sending') : cooldown > 0 ? t('account.verifyEmail.resendIn', { seconds: cooldown }) : t('account.verifyEmail.resend')}
                    </Button>
                  </div>
                )}

                {actionable && (
                  <div className="mt-auto">
                    <Button className="w-full" disabled={startPending || !emailVerified} onClick={() => onStartVerification(tier as 1 | 2)}>
                      <IdCard aria-hidden className="size-4" />
                      {startPending
                        ? t('account.kyc.startCard.starting')
                        : t(verificationStatus === 'resubmission_requested' ? 'account.kyc.statusCard.resubmit' : 'account.kyc.startCard.start', { tier })}
                    </Button>
                    {!emailVerified && <p className="mt-2 text-xs text-muted-foreground">{t('account.kyc.startCard.emailRequired')}</p>}
                  </div>
                )}
              </li>
            )
          })}
        </ol>

        <div className="border-t p-5">
          <div className="flex items-start gap-3">
            <StatusIcon aria-hidden className={`mt-0.5 size-5 shrink-0 ${(verificationStatus === 'pending' || verificationStatus === 'initiated') ? 'animate-spin text-primary' : 'text-muted-foreground'}`} />
            <div className="min-w-0 flex-1 space-y-3">
              <div>
                <p className="font-medium">{t(titleKey)}</p>
                <p className="text-sm text-muted-foreground">{t(messageKey, { tier: t('account.kyc.tierName', { tier: currentTier }) })}</p>
              </div>

              {(verificationStatus === 'rejected' || verificationStatus === 'resubmission_requested') && (
                <div className="space-y-3 rounded-lg border bg-muted/30 p-4">
                  {providerComment && (
                    <div>
                      <p className="text-sm font-medium">{t('account.kyc.statusCard.providerComment')}</p>
                      <p className="mt-1 text-sm text-muted-foreground">{providerComment}</p>
                    </div>
                  )}
                  {rejectLabels.length > 0 && (
                    <div>
                      <p className="text-sm font-medium">{t('account.kyc.statusCard.rejectLabels')}</p>
                      <div className="mt-1 flex flex-wrap gap-1.5">
                        {rejectLabels.map((label) => (
                          <Badge key={label} variant="outline" className="text-xs">
                            {REJECT_LABEL_TEXT[label as RejectLabelKey] ?? label}
                          </Badge>
                        ))}
                      </div>
                    </div>
                  )}
                  {verificationStatus === 'rejected' && <p className="text-sm text-muted-foreground">{t('account.kyc.statusCard.rejectedGuidance')}</p>}
                </div>
              )}

              {verificationStatus === 'approved' && (
                <div className="grid gap-2 rounded-lg border bg-success/5 p-4 text-sm sm:grid-cols-2">
                  <div>
                    <p className="text-xs text-muted-foreground">{t('account.kyc.statusCard.newTier')}</p>
                    <p className="font-medium">{t('account.kyc.tierName', { tier: currentTier })}</p>
                  </div>
                  {tierExpiresAt && (
                    <div>
                      <p className="text-xs text-muted-foreground">{t('account.kyc.statusCard.expiresAt')}</p>
                      <p className="font-medium">{dateTime(tierExpiresAt)}</p>
                    </div>
                  )}
                </div>
              )}

              {submittedAt && (verificationStatus === 'initiated' || verificationStatus === 'pending' || verificationStatus === 'in_review') && (
                <p className="text-xs text-muted-foreground">{t('account.kyc.statusCard.submittedAt', { time: dateTime(submittedAt) })}</p>
              )}
              {decidedAt && (verificationStatus === 'approved' || verificationStatus === 'rejected' || verificationStatus === 'expired') && (
                <p className="text-xs text-muted-foreground">{t('account.kyc.statusCard.decidedAt', { time: dateTime(decidedAt) })}</p>
              )}


            </div>
          </div>
        </div>
      </CardContent>
    </Card>
  )
}
