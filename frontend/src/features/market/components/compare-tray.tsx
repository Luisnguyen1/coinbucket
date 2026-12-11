import { Link } from '@tanstack/react-router'
import { ArrowRight, GitCompareArrows, X } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { Button, buttonVariants } from '@/components/ui/button'
import { cn } from '@/lib/utils'

import { CoinIcon } from './coin-icon'

export type CompareSelectionCoin = {
  slug: string
  symbol: string
  name: string
  imageUrl: string | null
}

type CompareTrayProps = {
  selectedCoins: CompareSelectionCoin[]
  maxCount?: number
  onRemove: (slug: string) => void
  onClear: () => void
}

/**
 * Floating bottom comparison bar shown when >= 1 coin is selected from the market table.
 * Floating surface per DESIGN.md: `--shadow-overlay`, no border.
 */
export function CompareTray({
  selectedCoins,
  maxCount = 4,
  onRemove,
  onClear,
}: CompareTrayProps) {
  const { t } = useTranslation()

  if (selectedCoins.length === 0) return null

  const coinsParam = selectedCoins.map((c) => c.slug).join(',')

  return (
    <div
      role="region"
      aria-label={t('market.compare.column')}
      className="pointer-events-none fixed inset-x-0 bottom-4 z-40 mx-auto max-w-4xl px-4"
    >
      <div className="pointer-events-auto flex flex-wrap items-center justify-between gap-3 rounded-xl bg-popover px-4 py-3 shadow-[var(--shadow-overlay)]">
        <div className="flex flex-wrap items-center gap-2">
          <span className="inline-flex items-center gap-1.5 text-xs font-medium text-muted-foreground tabular-nums">
            <GitCompareArrows aria-hidden className="size-4 text-link" />
            {t('market.compare.trayCount', { count: selectedCoins.length, max: maxCount })}
          </span>

          <div className="flex flex-wrap items-center gap-1.5">
            {selectedCoins.map((coin) => (
              <span
                key={coin.slug}
                className="inline-flex items-center gap-1.5 rounded-full bg-secondary py-1 pr-1.5 pl-2 text-xs font-medium text-secondary-foreground"
              >
                <CoinIcon
                  src={coin.imageUrl}
                  symbol={coin.symbol}
                  slug={coin.slug}
                  className="size-4"
                />
                <span className="uppercase">{coin.symbol}</span>
                <button
                  type="button"
                  onClick={() => onRemove(coin.slug)}
                  aria-label={t('market.compare.remove', { name: coin.name })}
                  className="inline-flex size-4 cursor-pointer items-center justify-center rounded-full text-muted-foreground transition-colors hover:bg-accent hover:text-foreground"
                >
                  <X aria-hidden className="size-3" />
                </button>
              </span>
            ))}
          </div>
        </div>

        <div className="ml-auto flex items-center gap-2">
          <Button type="button" variant="ghost" size="sm" onClick={onClear}>
            {t('market.compare.clear')}
          </Button>
          <Link
            to={'/compare' as string}
            search={{ coins: coinsParam } as Record<string, string>}
            className={cn(buttonVariants({ size: 'sm' }))}
          >
            <span>{t('market.compare.trayAction', { count: selectedCoins.length })}</span>
            <ArrowRight aria-hidden className="size-3.5" />
          </Link>
        </div>
      </div>
    </div>
  )
}
