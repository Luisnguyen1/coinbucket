import { createFileRoute, Link, redirect } from '@tanstack/react-router'
import { Star } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { buttonVariants } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { CoinTable } from '@/features/market/components/coin-table'
import { useWatchedSlugs, useWatchlist } from '@/features/market/hooks/use-watchlist'

export const Route = createFileRoute('/watchlist')({
  // Protected route: bounce anonymous users to login and come back afterwards.
  beforeLoad: ({ context, location }) => {
    if (!context.isAuthenticated()) {
      throw redirect({ to: '/login', search: { redirect: location.href } })
    }
  },
  component: WatchlistPage,
})

function WatchlistPage() {
  const { t } = useTranslation()
  const { data, isLoading, isError, error } = useWatchlist()
  const watchedSlugs = useWatchedSlugs()

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <h1 className="text-2xl font-semibold tracking-tight">{t('watchlist.title')}</h1>
        <p className="text-sm text-muted-foreground">{t('watchlist.subtitle')}</p>
      </div>

      <Card className="py-3">
        {isError ? (
          <p className="py-10 text-center text-sm text-destructive">
            {t('watchlist.loadError', { message: error.message })}
          </p>
        ) : !isLoading && data?.length === 0 ? (
          <div className="flex flex-col items-center gap-4 px-6 py-12 text-center">
            <span
              aria-hidden
              className="flex size-11 items-center justify-center rounded-full bg-muted"
            >
              <Star className="size-5 text-muted-foreground" />
            </span>
            <p className="max-w-sm text-sm leading-relaxed text-muted-foreground">
              {t('watchlist.empty')}
            </p>
            <Link to="/" className={buttonVariants({ variant: 'outline' })}>
              {t('watchlist.browse')}
            </Link>
          </div>
        ) : (
          <CoinTable coins={data ?? []} isLoading={isLoading} watchedSlugs={watchedSlugs} />
        )}
      </Card>
    </div>
  )
}
