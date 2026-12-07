import { createFileRoute, redirect } from '@tanstack/react-router'
import { lazy, Suspense, useEffect, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { useQueryClient } from '@tanstack/react-query'
import { AlertCircle, Loader2 } from 'lucide-react'

import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Card, CardContent } from '@/components/ui/card'
import { Skeleton } from '@/components/ui/skeleton'
import { LimitsCard } from '@/features/kyc/components/limits-card'
import { TierProgress } from '@/features/kyc/components/tier-progress'
import { DevSimulatePanel } from '@/features/kyc/components/dev-simulate-panel'
import { kycKeys } from '@/features/kyc/api/kyc-api'
import { useKycStatus, useRefreshAccessToken, useStartVerification } from '@/features/kyc/hooks/use-kyc'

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
  const queryClient = useQueryClient()

  const kyc = useKycStatus({ enabled: true })
  const startVerification = useStartVerification()
  const refreshToken = useRefreshAccessToken()

  const [widgetToken, setWidgetToken] = useState<{ token: string; expiresAt: string } | null>(null)
  const [widgetError, setWidgetError] = useState<string | null>(null)
  const tokenRequestedRef = useRef(false)

  const profile = kyc.data
  const latest = profile?.verifications[0]
  const currentTier = (profile?.currentTier === 'Tier2' ? 2 : profile?.currentTier === 'Tier1' ? 1 : 0) as 0 | 1 | 2
  const status = latest?.status
    ? (String(latest.status).toLowerCase() as
        | 'none'
        | 'initiated'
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
  const providerReference = profile?.providerReference

  useEffect(() => {
    if ((status === 'initiated' || status === 'pending' || status === 'in_review') && providerReference && !widgetToken && !tokenRequestedRef.current) {
      tokenRequestedRef.current = true
      void refreshToken
        .mutateAsync()
        .then((res) => {
          setWidgetToken({ token: res.accessToken, expiresAt: res.accessTokenExpiresAt })
        })
        .catch(() => {
          tokenRequestedRef.current = false
          setWidgetError(t('account.kyc.widget.tokenError'))
        })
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
        <Skeleton className="h-72 w-full" />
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
        providerComment={latest?.providerComment ?? undefined}
        rejectLabels={latest?.rejectLabels ?? []}
        submittedAt={latest?.submittedAt ?? undefined}
        decidedAt={latest?.decidedAt ?? undefined}
        tierExpiresAt={profile?.tierExpiresAt ?? undefined}
        reverificationRequired={profile?.reverificationRequired ?? false}
        canStart={canStart}
        startPending={startVerification.isPending}
        onStartVerification={handleStart}
      />

      <LimitsCard
        currentTier={currentTier}
        active={status === 'initiated' || status === 'pending' || status === 'in_review'}
      />

      {(status === 'initiated' || status === 'pending' || status === 'in_review') && widgetToken && (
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

      {isDevProvider && latest?.id && <DevSimulatePanel verificationId={latest.id} providerLevelName={String(latest.targetTier)} isPending={false} />}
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
