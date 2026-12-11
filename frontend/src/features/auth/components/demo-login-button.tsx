import { useQueryClient } from '@tanstack/react-query'
import { useNavigate } from '@tanstack/react-router'
import { FlaskConical } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Button } from '@/components/ui/button'
import { marketKeys, marketQueries, watchlistApi } from '@/features/market/api/market-api'
import { ApiError, isProblemCode } from '@/lib/api/client'
import { isTwoFactorChallenge } from '@/lib/api/types'

import { useLogin, useRegister } from '../hooks/use-auth'

const DEMO_EMAIL = 'demo@coinbucket.local'
const DEMO_PASSWORD = 'SatoshiQuant!2026#'
const DEMO_DISPLAY_NAME = 'Demo Researcher'
const DEFAULT_DEMO_WATCHLIST = ['bitcoin', 'ethereum'] as const

/**
 * One-click research demo sign-in button: signs into the shared demo researcher
 * account (auto-registering it on a fresh database), seeds default watchlist
 * coins if empty, and navigates to the target in-app route.
 */
export function DemoLoginButton({ redirectTo }: { redirectTo?: string }) {
  const { t } = useTranslation()
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const login = useLogin()
  const registerUser = useRegister()
  const [isPending, setIsPending] = useState(false)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  const handleDemoLogin = async () => {
    setErrorMessage(null)
    setIsPending(true)

    try {
      let loginResult
      try {
        loginResult = await login.mutateAsync({
          email: DEMO_EMAIL,
          password: DEMO_PASSWORD,
        })
      } catch (err) {
        const isInvalidCreds =
          isProblemCode(err, 'Identity.InvalidCredentials') ||
          (err instanceof ApiError && err.status === 401)
        if (!isInvalidCreds) {
          throw err
        }

        // Fresh database: create the demo researcher account, then sign in so
        // useLogin's onSuccess sets the in-memory access token via setSession.
        await registerUser.mutateAsync({
          email: DEMO_EMAIL,
          password: DEMO_PASSWORD,
          displayName: DEMO_DISPLAY_NAME,
        })

        loginResult = await login.mutateAsync({
          email: DEMO_EMAIL,
          password: DEMO_PASSWORD,
        })
      }

      if (isTwoFactorChallenge(loginResult)) {
        setErrorMessage(t('auth.demoError'))
        return
      }

      // Best-effort seed of BTC & ETH so Watchlist Sync / Alerts work immediately.
      try {
        const currentWatchlist = await queryClient.fetchQuery(marketQueries.watchlist())
        if (currentWatchlist.length === 0) {
          await Promise.allSettled(
            DEFAULT_DEMO_WATCHLIST.map((slug) => watchlistApi.add(slug)),
          )
          await queryClient.invalidateQueries({ queryKey: marketKeys.watchlist() })
        }
      } catch {
        // Non-fatal: sign-in remains valid even if watchlist seeding fails.
      }

      await navigate({ to: redirectTo ?? '/' })
    } catch {
      const message = t('auth.demoError')
      setErrorMessage(message)
      toast.error(message)
    } finally {
      setIsPending(false)
    }
  }

  return (
    <div className="mt-6 grid gap-3 border-t pt-5">
      <Button
        type="button"
        variant="outline"
        size="lg"
        className="w-full"
        loading={isPending}
        onClick={() => void handleDemoLogin()}
      >
        {!isPending && <FlaskConical aria-hidden className="size-4 text-link" />}
        {t('auth.demoButton')}
      </Button>
      <p className="text-center text-xs leading-relaxed text-muted-foreground">
        {t('auth.demoHint')}
      </p>
      {errorMessage && (
        <p role="alert" className="text-center text-sm text-destructive">
          {errorMessage}
        </p>
      )}
    </div>
  )
}
