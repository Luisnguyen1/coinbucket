import { AlertCircle, CheckCircle2, Clock, FileX2, IdCard, Loader2, ShieldAlert, UserSearch } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { useFormat } from '@/lib/format'

import { REJECT_LABEL_TEXT, type RejectLabelKey } from '../lib/reject-labels'

type Status =
  | 'none'
  | 'pending'
  | 'in_review'
  | 'approved'
  | 'rejected'
  | 'expired'
  | 'resubmission_requested'
  | undefined

export function VerificationStatusCard({
  tier,
  status,
  providerComment,
  rejectLabels = [],
  submittedAt,
  decidedAt,
  tierExpiresAt,
  onStartVerification,
  nextTier,
  emailVerified = true,
}: {
  tier: 0 | 1 | 2
  status: Status
  providerComment?: string
  rejectLabels?: readonly string[]
  submittedAt?: string
  decidedAt?: string
  tierExpiresAt?: string
  onStartVerification?: (targetTier: 1 | 2) => void
  nextTier?: 1 | 2
  emailVerified?: boolean
}) {
  const { t } = useTranslation()
  const { dateTime } = useFormat()

  const badgeVariant =
    status === 'approved' ? 'success' : status === 'rejected' ? 'destructive' : status === 'expired' ? 'warning' : 'secondary'

  const Icon =
    status === 'approved'
      ? CheckCircle2
      : status === 'rejected'
        ? AlertCircle
        : status === 'expired'
          ? ShieldAlert
          : status === 'resubmission_requested'
            ? FileX2
            : status === 'in_review'
              ? UserSearch
              : status === 'pending'
                ? Loader2
                : Clock

  const titleKey =
    status === 'pending'
      ? 'account.kyc.statusCard.pending.title'
      : status === 'in_review'
        ? 'account.kyc.statusCard.inReview.title'
        : status === 'approved'
          ? 'account.kyc.statusCard.approved.title'
          : status === 'rejected'
            ? 'account.kyc.statusCard.rejected.title'
            : status === 'expired'
              ? 'account.kyc.statusCard.expired.title'
              : status === 'resubmission_requested'
                ? 'account.kyc.statusCard.resubmission.title'
                : 'account.kyc.statusCard.none.title'

  const messageKey =
    status === 'pending'
      ? 'account.kyc.statusCard.pending.message'
      : status === 'in_review'
        ? 'account.kyc.statusCard.inReview.message'
        : status === 'approved'
          ? 'account.kyc.statusCard.approved.message'
          : status === 'rejected'
            ? 'account.kyc.statusCard.rejected.message'
            : status === 'expired'
              ? 'account.kyc.statusCard.expired.message'
              : status === 'resubmission_requested'
                ? 'account.kyc.statusCard.resubmission.message'
                : 'account.kyc.statusCard.none.message'

  const statusLabelKey =
    status === 'pending'
      ? 'account.kyc.statusCard.status.pending'
      : status === 'in_review'
        ? 'account.kyc.statusCard.status.in_review'
        : status === 'approved'
          ? 'account.kyc.statusCard.status.approved'
          : status === 'rejected'
            ? 'account.kyc.statusCard.status.rejected'
            : status === 'expired'
              ? 'account.kyc.statusCard.status.expired'
              : 'account.kyc.statusCard.status.none'

  const showStart =
    (status === undefined || status === 'none' || status === 'rejected' || status === 'expired' || status === 'resubmission_requested') &&
    !!nextTier &&
    !!onStartVerification

  return (
    <Card>
      <CardHeader>
        <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <CardTitle>{t('account.kyc.statusCard.title')}</CardTitle>
            <CardDescription>{t('account.kyc.statusCard.description')}</CardDescription>
          </div>
          <Badge variant={badgeVariant}>{t(statusLabelKey)}</Badge>
        </div>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        <div className="flex items-start gap-3">
          <Icon aria-hidden className={`mt-0.5 size-5 shrink-0 ${status === 'pending' ? 'animate-spin text-primary' : 'text-muted-foreground'}`} />
          <div className="flex flex-col gap-1">
            <p className="font-medium">{t(titleKey)}</p>
            <p className="text-sm text-muted-foreground">{t(messageKey, { tier: t('account.kyc.tierName', { tier }) })}</p>
          </div>
        </div>

        {(status === 'rejected' || status === 'resubmission_requested') && (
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
            {status === 'rejected' && (
              <p className="text-sm text-muted-foreground">{t('account.kyc.statusCard.rejectedGuidance')}</p>
            )}
          </div>
        )}

        {status === 'approved' && (
          <div className="grid gap-2 rounded-lg border bg-success/5 p-4 text-sm sm:grid-cols-2">
            <div>
              <p className="text-xs text-muted-foreground">{t('account.kyc.statusCard.newTier')}</p>
              <p className="font-medium">{t('account.kyc.tierName', { tier })}</p>
            </div>
            {tierExpiresAt && (
              <div>
                <p className="text-xs text-muted-foreground">{t('account.kyc.statusCard.expiresAt')}</p>
                <p className="font-medium">{dateTime(tierExpiresAt)}</p>
              </div>
            )}
          </div>
        )}

        {submittedAt && (status === 'pending' || status === 'in_review') && (
          <p className="text-xs text-muted-foreground">{t('account.kyc.statusCard.submittedAt', { time: dateTime(submittedAt) })}</p>
        )}
        {decidedAt && (status === 'approved' || status === 'rejected' || status === 'expired') && (
          <p className="text-xs text-muted-foreground">{t('account.kyc.statusCard.decidedAt', { time: dateTime(decidedAt) })}</p>
        )}

        {showStart && nextTier && onStartVerification && emailVerified && (
          <Button onClick={() => onStartVerification(nextTier)} className="w-full sm:w-auto">
            <IdCard aria-hidden className="size-4" />
            {t(status === 'resubmission_requested' ? 'account.kyc.statusCard.resubmit' : 'account.kyc.startCard.start', {
              tier: nextTier,
            })}
          </Button>
        )}

        {showStart && nextTier && !emailVerified && (
          <Alert variant="warning">
            <ShieldAlert aria-hidden />
            <AlertTitle>{t('account.kyc.statusCard.emailNotVerified')}</AlertTitle>
            <AlertDescription>{t('account.kyc.statusCard.emailNotVerifiedDesc')}</AlertDescription>
          </Alert>
        )}
      </CardContent>
    </Card>
  )
}
