import { useTranslation } from 'react-i18next'

import { Skeleton } from '@/components/ui/skeleton'
import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

import { useCategories } from '../hooks/use-market-queries'

type CategoryPillsProps = {
  selectedCategory: string | undefined
  onSelectCategory: (categoryId: string | undefined) => void
  className?: string
}

/**
 * Horizontal scrollable category filter pills powered by GET /api/market/categories.
 * Clicking the active category resets back to "All".
 */
export function CategoryPills({
  selectedCategory,
  onSelectCategory,
  className,
}: CategoryPillsProps) {
  const { t } = useTranslation()
  const { number } = useFormat()
  const { data, isLoading } = useCategories()

  const pillClass = (active: boolean) =>
    cn(
      'inline-flex h-8 shrink-0 cursor-pointer items-center gap-1.5 rounded-full border px-3 text-xs font-medium transition-colors duration-150 focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none',
      active
        ? 'border-primary bg-primary text-primary-foreground'
        : 'border-border bg-card text-muted-foreground hover:border-foreground/25 hover:text-foreground',
    )

  return (
    <div
      role="group"
      aria-label={t('market.coin.categories')}
      className={cn('flex items-center gap-2 overflow-x-auto pb-1', className)}
    >
      <button
        type="button"
        aria-pressed={!selectedCategory}
        onClick={() => onSelectCategory(undefined)}
        className={pillClass(!selectedCategory)}
      >
        {t('market.categories.all')}
      </button>

      {isLoading
        ? Array.from({ length: 6 }, (_, i) => (
            <Skeleton key={i} className="h-8 w-20 shrink-0 rounded-full" />
          ))
        : (data ?? []).map((cat) => {
            const active = selectedCategory === cat.id
            return (
              <button
                key={cat.id}
                type="button"
                aria-pressed={active}
                onClick={() => onSelectCategory(active ? undefined : cat.id)}
                className={pillClass(active)}
              >
                <span>{cat.name}</span>
                {cat.coinCount > 0 && (
                  <span
                    className={cn(
                      'text-[11px] tabular-nums',
                      active ? 'text-primary-foreground/80' : 'text-muted-foreground/75',
                    )}
                  >
                    {number(cat.coinCount)}
                  </span>
                )}
              </button>
            )
          })}
    </div>
  )
}
