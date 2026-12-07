import { AlertCircle, CheckCircle2, Loader2 } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { RadioGroup, RadioGroupItem } from '@/components/ui/radio-group'
import { Separator } from '@/components/ui/separator'

import { useSimulateReview } from '../hooks/use-kyc'

/**
 * Dev-only panel shown when the Fake provider is active.
 * Allows manual approve/reject of the current verification without leaving the page.
 */
interface DevSimulatePanelProps {
  /** Current verification ID (from the latest KycVerificationDto). */
  verificationId?: string
  /** Provider level name (e.g., "basic-kyc-level"). */
  providerLevelName?: string
  /** Whether a simulation is in progress. */
  isPending?: boolean
}

export function DevSimulatePanel({
  verificationId,
  providerLevelName,
  isPending,
}: DevSimulatePanelProps) {
  const { t } = useTranslation()
  const [outcome, setOutcome] = useState<'GREEN' | 'RED'>('GREEN')
  const [rejectType, setRejectType] = useState<'FINAL' | 'RETRY'>('FINAL')
  const [rejectLabels, setRejectLabels] = useState<string[]>([])
  const [clientComment, setClientComment] = useState('')

  const simulate = useSimulateReview()

  const handleSimulate = () => {
    if (!verificationId) return
    simulate.mutate(
      {
        verificationId,
        answer: outcome,
        rejectType: outcome === 'RED' ? rejectType : null,
        rejectLabels: outcome === 'RED' && rejectLabels.length > 0 ? rejectLabels : null,
        clientComment: clientComment || null,
      },
      {
        onSuccess: () => {
          toast.success(t('account.kyc.devPanel.simulated'))
        },
        onError: (err) => {
          toast.error(err instanceof Error ? err.message : t('account.kyc.devPanel.failed'))
        },
      }
    )
  }

  const availableLabels = [
    'DOCUMENT_PAGE_MISSING',
    'DOCUMENT_EXPIRED',
    'BAD_SELFIE',
    'SELFIE_DOCUMENT_MISMATCH',
    'EXPIRATION_DATE',
    'DOCUMENT_UNREADABLE',
    'DOCUMENT_DAMAGED',
    'POA_DOCUMENT_OLD',
    'POA_ADDRESS_MISMATCH',
  ] as const

  if (!verificationId || isPending) return null

  return (
    <Card className="border-primary/30 bg-primary/5">
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          <Badge variant="secondary" className="text-xs">
            {t('account.kyc.devPanel.devOnly')}
          </Badge>
          {t('account.kyc.devPanel.title')}
        </CardTitle>
        <CardDescription>{t('account.kyc.devPanel.description')}</CardDescription>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        <div className="flex flex-col gap-2">
          <label className="text-sm font-medium">{t('account.kyc.devPanel.outcome')}</label>
          <RadioGroup
            value={outcome}
            onValueChange={(value) => setOutcome(value as 'GREEN' | 'RED')}
            className="grid grid-cols-2 gap-2"
          >
            <label className="flex items-center gap-2 rounded-lg border p-2 has-[input:checked]:border-success/50">
              <RadioGroupItem value="GREEN" className="mt-0" />
              <CheckCircle2 aria-hidden className="size-4 text-success" />
              <span>{t('account.kyc.devPanel.approve')}</span>
            </label>
            <label className="flex items-center gap-2 rounded-lg border p-2 has-[input:checked]:border-destructive/50">
              <RadioGroupItem value="RED" className="mt-0" />
              <AlertCircle aria-hidden className="size-4 text-destructive" />
              <span>{t('account.kyc.devPanel.reject')}</span>
            </label>
          </RadioGroup>
        </div>

        {outcome === 'RED' && (
          <div className="flex flex-col gap-3 border-t pt-3">
            <div className="flex flex-col gap-2">
              <label className="text-sm font-medium">{t('account.kyc.devPanel.rejectType')}</label>
              <RadioGroup
                value={rejectType}
                onValueChange={(value) => setRejectType(value as 'FINAL' | 'RETRY')}
                className="grid grid-cols-2 gap-2"
              >
                <label className="flex items-center gap-2 rounded-lg border p-2 has-[input:checked]:border-primary/50">
                  <RadioGroupItem value="FINAL" className="mt-0" />
                  <span>{t('account.kyc.devPanel.final')}</span>
                </label>
                <label className="flex items-center gap-2 rounded-lg border p-2 has-[input:checked]:border-primary/50">
                  <RadioGroupItem value="RETRY" className="mt-0" />
                  <span>{t('account.kyc.devPanel.retry')}</span>
                </label>
              </RadioGroup>
            </div>

            <div className="flex flex-col gap-2">
              <label className="text-sm font-medium">{t('account.kyc.devPanel.rejectLabels')}</label>
              <div className="flex flex-wrap gap-1.5">
                {availableLabels.map((label) => (
                  <label
                    key={label}
                    className="inline-flex items-center gap-1.5 rounded border px-2 py-1 text-xs cursor-pointer has-[input:checked]:border-primary has-[input:checked]:bg-primary/10"
                  >
                    <input
                      type="checkbox"
                      checked={rejectLabels.includes(label)}
                      onChange={(e) =>
                        setRejectLabels((prev) =>
                          e.target.checked ? [...prev, label] : prev.filter((l) => l !== label)
                        )
                      }
                      className="size-3.5"
                    />
                    <span>{label}</span>
                  </label>
                ))}
              </div>
            </div>

            <div className="flex flex-col gap-2">
              <label className="text-sm font-medium">{t('account.kyc.devPanel.clientComment')}</label>
              <textarea
                className="min-h-[60px] rounded-lg border px-3 py-2 text-sm focus-visible:ring-2 focus-visible:ring-ring"
                placeholder={t('account.kyc.devPanel.commentPlaceholder')}
                value={clientComment}
                onChange={(e) => setClientComment(e.target.value)}
              />
            </div>
          </div>
        )}

        <Separator />

        <div className="flex items-center gap-3">
          <Button
            onClick={handleSimulate}
            disabled={simulate.isPending}
            className={outcome === 'RED' ? 'bg-destructive hover:bg-destructive/90' : ''}
          >
            {simulate.isPending ? (
              <>
                <Loader2 aria-hidden className="size-4 animate-spin" />
                {t('account.kyc.devPanel.simulating')}
              </>
            ) : outcome === 'GREEN' ? (
              <>
                <CheckCircle2 aria-hidden className="size-4" />
                {t('account.kyc.devPanel.simulateApprove')}
              </>
            ) : (
              <>
                <AlertCircle aria-hidden className="size-4" />
                {t('account.kyc.devPanel.simulateReject')}
              </>
            )}
          </Button>
          {simulate.isPending && (
            <span className="text-sm text-muted-foreground">{t('account.kyc.devPanel.inProgress')}</span>
          )}
        </div>

        <p className="text-xs text-muted-foreground">
          {t('account.kyc.devPanel.note', { level: providerLevelName ?? 'unknown' })}
        </p>
      </CardContent>
    </Card>
  )
}
