import { createFileRoute, redirect } from '@tanstack/react-router'
import { lazy, Suspense, useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useQueryClient } from '@tanstack/react-query'
import { AlertCircle, IdCard, Loader2 } from 'lucide-react'

import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { TierProgress } from '@/features/kyc/components/tier-progress'
import { VerificationStatusCard } from '@/features/kyc/components/verification-status-card'
import { DevSimulatePanel } from '@/features/kyc/components/dev-simulate-panel'
import { kycKeys } from '@/features/kyc/api/kyc-api'
import { useKycStatus, useRefreshAccessToken, useStartVerification } from '@/features/kyc/hooks/use-kyc'
import { useFormat } from '@/lib/format'

const SumsubWidget = lazy(() => import('@/features/kyc/components/sumsub-widget'))

export const Route = createFileRoute('/account/verification')({
  beforeLoad: ({ context, location }) => {
    if (!context.isAuthenticated()) {
      throw redirect({ to: '/login', search: { redirect: location.href } })
    }
  },
  component: VerificationPage,
})

function VerificationPage() {
  const { t } = useTranslation()
  const { dateTime, relativeTime } = useFormat()
  const queryClient = useQueryClient()

  const kyc = useKycStatus({ enabled: true })
  const startVerification = useStartVerification()
  const refreshToken = useRefreshAccessToken()

  const [widgetToken, setWidgetToken] = useState<{ token: string; expiresAt: string } | null>(null)
  const [widgetError, setWidgetError] = useState<string | null>(null)

  const profile = kyc.data
  const latest = profile?.verifications[0]
  const currentTier = (profile?.currentTier === 'Tier2' ? 2 : profile?.currentTier === 'Tier1' ? 1 : 0) as 0 | 1 | 2
  const status = latest?.status
    ? (String(latest.status).toLowerCase() as
        | 'none'
        | 'pending'
        | 'in_review'
        | 'approved'
        | 'rejected'
        | 'expired'
        | 'resubmission_requested')
    : undefined
  const nextTier = (profile?.nextTier === 'Tier2' ? 2 : profile?.nextTier === 'Tier1' ? 1 : undefined) as 1 | 2 | undefined
  const canStart = profile?.canStartVerification ?? false
  const emailVerified = profile?.emailVerified ?? false
  const tierExpiresAt = profile?.tierExpiresAt ?? undefined
  const providerReference = profile?.providerReference

  useEffect(() => {
    if ((status === 'pending' || status === 'in_review') && providerReference && !widgetToken) {
      void refreshToken.mutateAsync().then((res) => {
        setWidgetToken({ token: res.accessToken, expiresAt: res.accessTokenExpiresAt })
      }).catch(() => setWidgetError(t('account.kyc.widget.tokenError')))
    }
  }, [status, providerReference, widgetToken, refreshToken, t])

  const handleStart = (targetTier: 1 | 2) => {
    startVerification.mutate(targetTier === 1 ? 'Tier1' : 'Tier2', {
      onSuccess: (res) => {
        void queryClient.invalidateQueries({ queryKey: kycKeys.all })
        setWidgetToken({ token: res.accessToken, expiresAt: res.accessTokenExpiresAt })
        setWidgetError(null)
      },
    })
  }

  if (kyc.isLoading) {
    return (
      <div className="flex flex-col gap-6">
        <Header />
        <Skeleton className="h-40 w-full" />
        <Skeleton className="h-48 w-full" />
      </div>
    )
  }

  if (kyc.isError) {
    return (
      <div className="flex flex-col gap-6">
        <Header />
        <Alert variant="destructive">
          <AlertCircle aria-hidden />
          <AlertTitle>{t('account.kyc.title')}</AlertTitle>
          <AlertDescription>{kyc.error.message}</AlertDescription>
        </Alert>
      </div>
    )
  }

  const isDevProvider = import.meta.env.DEV && latest?.provider === 'fake'

  return (
    <div className="flex flex-col gap-6">
      <Header />

      <TierProgress
        currentTier={currentTier}
        verificationStatus={status}
        nextTier={nextTier}
        emailVerified={emailVerified}
      />

      <div className="grid gap-6 lg:grid-cols-[1fr_420px]">
        <div className="flex flex-col gap-6">
          <VerificationStatusCard
            tier={currentTier}
            status={status}
            providerComment={latest?.providerComment ?? undefined}
            rejectLabels={latest?.rejectLabels ?? []}
            submittedAt={latest?.submittedAt ?? undefined}
            decidedAt={latest?.decidedAt ?? undefined}
            tierExpiresAt={tierExpiresAt}
            onStartVerification={handleStart}
            nextTier={nextTier}
            emailVerified={emailVerified}
          />

          {(status === 'approved' || status === 'expired') && tierExpiresAt && (
            <Card>
              <CardHeader>
                <CardTitle>{t('account.kyc.expiryInfo.title')}</CardTitle>
                <CardDescription>{t('account.kyc.expiryInfo.description')}</CardDescription>
              </CardHeader>
              <CardContent className="grid gap-2 text-sm sm:grid-cols-2">
                <div>
                  <p className="text-xs text-muted-foreground">{t('account.kyc.expiryInfo.currentTier')}</p>
                  <p className="font-medium">{t('account.kyc.tierName', { tier: currentTier })}</p>
                </div>
                <div>
                  <p className="text-xs text-muted-foreground">{t('account.kyc.expiryInfo.expiresAt')}</p>
                  <p className="font-medium">
                    {dateTime(tierExpiresAt)} ({relativeTime(tierExpiresAt)})
                  </p>
                </div>
              </CardContent>
            </Card>
          )}
        </div>

        <div className="flex flex-col gap-4">
          {(status === 'pending' || status === 'in_review') && widgetToken && (
            <div className="flex flex-col gap-2">
              <h3 className="text-sm font-medium">{t('account.kyc.widget.title')}</h3>
              <Suspense
                fallback={
                  <Card>
                    <CardContent className="flex items-center gap-2 p-6 text-muted-foreground">
                      <Loader2 aria-hidden className="size-5 animate-spin" />
                      <span>{t('account.kyc.widget.loading')}</span>
                    </CardContent>
                  </Card>
                }
              >
                <SumsubWidget
                  key={widgetToken.token}
                  accessToken={widgetToken.token}
                  accessTokenExpiresAt={widgetToken.expiresAt}
                  refreshAccessToken={async () => {
                    const res = await refreshToken.mutateAsync()
                    setWidgetToken({ token: res.accessToken, expiresAt: res.accessTokenExpiresAt })
                    return res.accessToken
                  }}
                  onSubmitted={() => {
                    void queryClient.invalidateQueries({ queryKey: kycKeys.all })
                  }}
                  onError={(msg) => setWidgetError(msg)}
                />
              </Suspense>
              {widgetError && <p className="text-sm text-destructive">{widgetError}</p>}
            </div>
          )}

          {(!status || status === 'none' || status === 'rejected' || status === 'expired' || status === 'resubmission_requested') &&
            canStart &&
            nextTier && (
              <Card className="sticky top-4">
                <CardContent className="p-6 text-center">
                  <p className="mb-4 text-sm text-muted-foreground">
                    {t('account.kyc.startCard.message', { tier: nextTier })}
                  </p>
                  <Button
                    onClick={() => handleStart(nextTier)}
                    disabled={startVerification.isPending || !emailVerified}
                    className="w-full"
                    size="lg"
                  >
                    <IdCard aria-hidden className="size-4" />
                    {startVerification.isPending
                      ? t('account.kyc.startCard.starting')
                      : t('account.kyc.startCard.start', { tier: nextTier })}
                  </Button>
                  {!emailVerified && (
                    <p className="mt-3 text-xs text-muted-foreground">{t('account.kyc.startCard.emailRequired')}</p>
                  )}
                </CardContent>
              </Card>
            )}

          {isDevProvider && latest?.id && (
            <DevSimulatePanel
              verificationId={latest.id}
              providerLevelName={String(latest.targetTier)}
              isPending={false}
            />
          )}
        </div>
      </div>
    </div>
  )
}

function Header() {
  const { t } = useTranslation()
  return (
    <div className="flex flex-col gap-1">
      <h2 className="text-lg font-semibold tracking-tight">{t('account.kyc.pageTitle')}</h2>
      <p className="text-sm text-muted-foreground">{t('account.kyc.pageDescription')}</p>
    </div>
  )
}
