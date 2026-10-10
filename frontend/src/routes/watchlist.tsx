import { createFileRoute, Link, redirect } from '@tanstack/react-router'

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
  const { data, isLoading, isError, error } = useWatchlist()
  const watchedSlugs = useWatchedSlugs()

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <h1 className="text-2xl font-semibold tracking-tight">Watchlist</h1>
        <p className="text-sm text-muted-foreground">Coins you are tracking.</p>
      </div>

      <Card className="py-3">
        {isError ? (
          <p className="py-10 text-center text-sm text-destructive">
            Could not load watchlist: {error.message}
          </p>
        ) : !isLoading && data?.length === 0 ? (
          <div className="flex flex-col items-center gap-4 py-12 text-center">
            <p className="text-sm text-muted-foreground">
              Your watchlist is empty. Star coins on the markets page to track them here.
            </p>
            <Link to="/" className={buttonVariants({ variant: 'outline' })}>
              Browse markets
            </Link>
          </div>
        ) : (
          <CoinTable coins={data ?? []} isLoading={isLoading} watchedSlugs={watchedSlugs} />
        )}
      </Card>
    </div>
  )
}
