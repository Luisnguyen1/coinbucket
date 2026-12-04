import { Check, IdCard, Loader2, Mail, MapPin, Shield } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { emailVerificationApi } from '@/features/account/api/account-api'
import { useAuth } from '@/features/auth/hooks/use-auth'
import { ApiError } from '@/lib/api/client'

type Status = 'none' | 'pending' | 'in_review' | 'approved' | 'rejected' | 'expired' | 'resubmission_requested' | undefined

const RESEND_COOLDOWN_SECONDS = 60

export function TierProgress({
  currentTier,
  verificationStatus,
  nextTier,
  emailVerified,
}: {
  currentTier: 0 | 1 | 2
  verificationStatus: Status
  nextTier?: 1 | 2
  emailVerified: boolean
}) {
  const { t } = useTranslation()
  const { user } = useAuth()
  const active = verificationStatus === 'pending' || verificationStatus === 'in_review'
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
    {
      tier: 0 as const,
      icon: Mail,
      label: t('account.kyc.tierName', { tier: 0 }),
      desc: t('account.kyc.tiers.level0'),
      reached: currentTier >= 1 || emailVerified,
    },
    {
      tier: 1 as const,
      icon: IdCard,
      label: t('account.kyc.tierName', { tier: 1 }),
      desc: t('account.kyc.tiers.level1'),
      reached: currentTier >= 1,
    },
    {
      tier: 2 as const,
      icon: MapPin,
      label: t('account.kyc.tierName', { tier: 2 }),
      desc: t('account.kyc.tiers.level2'),
      reached: currentTier >= 2,
    },
  ]

  return (
    <Card className="overflow-hidden">
      <CardHeader className="border-b bg-muted/20">
        <CardTitle>{t('account.kyc.tiers.title')}</CardTitle>
        <CardDescription>{t('account.kyc.tiers.description')}</CardDescription>
      </CardHeader>
      <CardContent className="p-0">
        <ol className="grid divide-y sm:grid-cols-3 sm:divide-x sm:divide-y-0">
          {tiers.map(({ tier, icon: Icon, label, desc, reached }) => {
            const processing = active && nextTier === tier && !reached
            const isNext = nextTier === tier && !reached && !processing
            return (
              <li key={tier} className="flex flex-col gap-3 p-5">
                <div className="flex items-center gap-3">
                  <span
                    className={`flex size-10 items-center justify-center rounded-full border text-sm transition-colors ${
                      reached
                        ? 'border-transparent bg-primary text-primary-foreground'
                        : processing
                          ? 'border-primary/40 bg-primary/10 text-primary ring-4 ring-primary/10'
                          : 'border-border bg-background text-muted-foreground'
                    }`}
                  >
                    {reached ? <Check aria-hidden className="size-4" /> : <Icon aria-hidden className="size-4" />}
                  </span>
                  <div className="min-w-0">
                    <p className={`text-sm font-medium ${reached || processing ? 'text-foreground' : 'text-muted-foreground'}`}>
                      {label}
                    </p>
                    <div className="mt-1 flex items-center gap-2">
                      {reached && <Badge variant="success">{t('account.kyc.statusCard.status.approved')}</Badge>}
                      {processing && (
                        <span className="inline-flex items-center gap-1 text-xs text-primary">
                          <Loader2 aria-hidden className="size-3 animate-spin" />
                          {t('account.kyc.status.pending')}
                        </span>
                      )}
                      {isNext && <Badge variant="outline">{t('account.kyc.submit.tierLabel')}</Badge>}
                    </div>
                  </div>
                </div>
                <p className="text-xs leading-relaxed text-muted-foreground">{desc}</p>

                {tier === 0 && !emailVerified && (
                  <div className="mt-auto rounded-lg border border-primary/20 bg-primary/5 p-3">
                    <p className="text-xs text-muted-foreground">{t('account.kyc.tiers.emailRequiredHint')}</p>
                    <Button
                      size="sm"
                      variant="outline"
                      className="mt-2"
                      disabled={sending || cooldown > 0 || !user?.email}
                      onClick={() => void resend()}
                    >
                      <Shield aria-hidden className="size-3.5" />
                      {sending
                        ? t('account.verifyEmail.sending')
                        : cooldown > 0
                          ? t('account.verifyEmail.resendIn', { seconds: cooldown })
                          : t('account.verifyEmail.resend')}
                    </Button>
                  </div>
                )}
              </li>
            )
          })}
        </ol>
      </CardContent>
    </Card>
  )
}
