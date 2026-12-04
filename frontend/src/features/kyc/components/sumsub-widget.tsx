import SumsubWebSdk from '@sumsub/websdk-react'
import { AlertCircle, RefreshCw } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Card, CardContent } from '@/components/ui/card'

interface SumsubWidgetProps {
  accessToken: string
  accessTokenExpiresAt: string
  refreshAccessToken: () => Promise<string>
  onSubmitted: () => void
  onError: (message: string) => void
}

/**
 * Sumsub WebSDK mount. Lazy-loaded by the route so it never lands in the main bundle.
 * `expirationHandler` pulls a fresh short-lived token from the backend (KYC-002).
 */
export default function SumsubWidget({
  accessToken,
  accessTokenExpiresAt: _accessTokenExpiresAt,
  refreshAccessToken,
  onSubmitted,
  onError,
}: SumsubWidgetProps) {
  const { t, i18n } = useTranslation()
  const [sdkError, setSdkError] = useState<string | null>(null)
  const [token, setToken] = useState(accessToken)
  const [nonce, setNonce] = useState(0)

  if (sdkError) {
    return (
      <Card className="border-destructive/50">
        <CardContent className="flex flex-col gap-3 p-6">
          <div className="flex items-center gap-2 text-destructive">
            <AlertCircle aria-hidden className="size-5" />
            <span className="font-medium">{t('account.kyc.widget.errorTitle')}</span>
          </div>
          <p className="text-sm text-muted-foreground">{sdkError}</p>
          <button
            type="button"
            className="inline-flex items-center gap-2 rounded-lg border px-3 py-2 text-sm hover:bg-accent"
            onClick={() => {
              setSdkError(null)
              setNonce((n) => n + 1)
            }}
          >
            <RefreshCw aria-hidden className="size-4" />
            {t('account.kyc.widget.retry')}
          </button>
        </CardContent>
      </Card>
    )
  }

  return (
    <SumsubWebSdk
      key={nonce}
      accessToken={token}
      expirationHandler={async () => {
        const next = await refreshAccessToken()
        setToken(next)
        return next
      }}
      config={{ lang: i18n.language.startsWith('vi') ? 'vi' : 'en' }}
      onMessage={(message: unknown) => {
        const type = typeof message === 'string' ? message : (message as { type?: string } | null)?.type
        if (type === 'idCheck.onApplicantSubmitted') {
          onSubmitted()
        }
      }}
      onError={(error: unknown) => {
        const msg = error instanceof Error ? error.message : String(error)
        setSdkError(msg)
        onError(msg)
      }}
      style={{ width: '100%', minHeight: 560 }}
    />
  )
}
