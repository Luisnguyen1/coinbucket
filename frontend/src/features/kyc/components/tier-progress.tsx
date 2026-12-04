import { Check, IdCard, Loader2, MapPin, Shield } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Badge } from '@/components/ui/badge'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'

type Status = 'none' | 'pending' | 'in_review' | 'approved' | 'rejected' | 'expired' | 'resubmission_requested' | undefined

export function TierProgress({
  currentTier,
  verificationStatus,
  nextTier,
}: {
  currentTier: 0 | 1 | 2
  verificationStatus: Status
  nextTier?: 1 | 2
}) {
  const { t } = useTranslation()
  const active = verificationStatus === 'pending' || verificationStatus === 'in_review'

  const tiers = [
    { tier: 0 as const, icon: Shield, label: t('account.kyc.tierName', { tier: 0 }), desc: t('account.kyc.tiers.level0') },
    { tier: 1 as const, icon: IdCard, label: t('account.kyc.tierName', { tier: 1 }), desc: t('account.kyc.tiers.level1') },
    { tier: 2 as const, icon: MapPin, label: t('account.kyc.tierName', { tier: 2 }), desc: t('account.kyc.tiers.level2') },
  ]

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t('account.kyc.tiers.title')}</CardTitle>
        <CardDescription>{t('account.kyc.tiers.description')}</CardDescription>
      </CardHeader>
      <CardContent>
        <ol className="grid gap-4 sm:grid-cols-3">
          {tiers.map(({ tier, icon: Icon, label, desc }) => {
            const reached = currentTier >= tier
            const processing = active && nextTier === tier && !reached
            return (
              <li key={tier} className="flex flex-col gap-2 rounded-lg border p-3">
                <div className="flex items-center gap-2">
                  <span
                    className={`flex size-8 items-center justify-center rounded-full border text-sm ${
                      reached
                        ? 'border-transparent bg-primary text-primary-foreground'
                        : processing
                          ? 'border-primary text-primary'
                          : 'border-border text-muted-foreground'
                    }`}
                  >
                    {reached ? <Check aria-hidden className="size-4" /> : <Icon aria-hidden className="size-4" />}
                  </span>
                  <span className={`text-sm font-medium ${reached || processing ? 'text-foreground' : 'text-muted-foreground'}`}>
                    {label}
                  </span>
                  {processing && <Loader2 aria-hidden className="size-3.5 animate-spin text-primary" />}
                  {nextTier === tier && !reached && !processing && (
                    <Badge variant="outline" className="text-xs">
                      {t('account.kyc.submit.tierLabel')}
                    </Badge>
                  )}
                </div>
                <p className="text-xs text-muted-foreground">{desc}</p>
              </li>
            )
          })}
        </ol>
      </CardContent>
    </Card>
  )
}
