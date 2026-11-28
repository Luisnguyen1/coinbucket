import { Eye, EyeOff } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import type { MyAssets } from '@/features/trading/api/types'
import { useFormat } from '@/lib/format'

import { useCountUp } from '../hooks/use-count-up'

const MASK = '••••••'

/**
 * Wallet hero: the estimated total as one big tabular numeral with a count-up
 * on first paint, a quiet available/in-orders sub-line and a balances
 * visibility toggle (masks every figure on the page). The single ambient amber
 * glow of the page sits behind it, dark theme only.
 */
export function BalanceHero({
  assets,
  isLoading,
  hidden,
  onToggleHidden,
}: {
  assets: MyAssets | undefined
  isLoading: boolean
  hidden: boolean
  onToggleHidden: () => void
}) {
  const { t } = useTranslation()
  const fmt = useFormat()

  const total = assets ? Number(assets.estimatedUsdTotal) : null
  const animated = useCountUp(total)

  const available = assets ? assets.balances.reduce((sum, b) => sum + Number(b.available), 0) : null
  const locked = assets ? assets.balances.reduce((sum, b) => sum + Number(b.locked), 0) : null

  return (
    <section className="enter-up relative overflow-hidden rounded-xl border bg-card px-5 py-6 sm:px-7 sm:py-7">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="flex min-w-0 flex-col gap-1.5">
          <h2 className="text-sm font-medium text-muted-foreground">
            {t('wallet.hero.totalValue')}
          </h2>
          {isLoading || animated == null ? (
            <Skeleton className="skeleton-shimmer h-11 w-56 sm:h-12 sm:w-72" />
          ) : (
            <p
              className="text-4xl font-semibold tracking-tight tabular-nums sm:text-5xl"
              aria-live="polite"
            >
              {hidden ? MASK : fmt.price(animated)}
            </p>
          )}
          <p className="flex flex-wrap items-center gap-x-2 text-sm text-muted-foreground tabular-nums">
            {assets ? (
              <>
                <span>
                  {t('wallet.hero.available')}{' '}
                  <span className="text-foreground">{hidden ? MASK : fmt.price(available)}</span>
                </span>
                <span className="text-border" aria-hidden>
                  ·
                </span>
                <span>
                  {t('wallet.hero.inOrders')}{' '}
                  <span className="text-foreground">{hidden ? MASK : fmt.price(locked)}</span>
                </span>
              </>
            ) : (
              <Skeleton className="skeleton-shimmer h-4 w-64" />
            )}
          </p>
        </div>
        <Button
          type="button"
          variant="ghost"
          size="icon"
          className="size-8"
          aria-label={hidden ? t('wallet.hero.show') : t('wallet.hero.hide')}
          aria-pressed={hidden}
          onClick={onToggleHidden}
        >
          {hidden ? (
            <Eye aria-hidden className="size-4" />
          ) : (
            <EyeOff aria-hidden className="size-4" />
          )}
        </Button>
      </div>
    </section>
  )
}
