import type { QueryClient } from '@tanstack/react-query'
import { ReactQueryDevtools } from '@tanstack/react-query-devtools'
import { createRootRouteWithContext, Link, Outlet } from '@tanstack/react-router'
import { TanStackRouterDevtools } from '@tanstack/react-router-devtools'

import { Header } from '@/components/layout/header'
import { buttonVariants } from '@/components/ui/button'
import { EmailVerificationBanner } from '@/features/auth/components/email-verification-banner'
import { useMarketHub } from '@/features/market/hooks/use-market-hub'

export type RouterContext = {
  queryClient: QueryClient
  /** Reads current auth state at navigation time (used by protected routes' beforeLoad). */
  isAuthenticated: () => boolean
}

export const Route = createRootRouteWithContext<RouterContext>()({
  component: RootLayout,
  notFoundComponent: NotFound,
})

function RootLayout() {
  const hubStatus = useMarketHub()

  return (
    <div className="flex min-h-svh flex-col">
      <Header hubStatus={hubStatus} />
      <EmailVerificationBanner />
      <main className="mx-auto w-full max-w-7xl flex-1 px-4 py-6">
        <Outlet />
      </main>
      <footer className="border-t py-6 text-center text-xs text-muted-foreground">
        CoinBucket · Market data is for information only, not financial advice.
      </footer>
      {import.meta.env.DEV && (
        <>
          <ReactQueryDevtools buttonPosition="bottom-left" />
          <TanStackRouterDevtools position="bottom-right" />
        </>
      )}
    </div>
  )
}

function NotFound() {
  return (
    <div className="flex flex-col items-center gap-4 py-20 text-center">
      <h1 className="text-2xl font-semibold">Page not found</h1>
      <Link to="/" className={buttonVariants({ variant: 'outline' })}>
        Back to markets
      </Link>
    </div>
  )
}
