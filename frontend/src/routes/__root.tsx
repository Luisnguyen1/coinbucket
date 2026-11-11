import type { QueryClient } from '@tanstack/react-query'
import { ReactQueryDevtools } from '@tanstack/react-query-devtools'
import { createRootRouteWithContext, Link, Outlet } from '@tanstack/react-router'
import { TanStackRouterDevtools } from '@tanstack/react-router-devtools'
import { useTranslation } from 'react-i18next'
import { Toaster } from 'sonner'

import { Footer } from '@/components/layout/footer'
import { Header } from '@/components/layout/header'
import { buttonVariants } from '@/components/ui/button'
import { NotificationsBridge } from '@/features/account/components/notifications-bridge'
import { useFxRates } from '@/features/market/api/market-api'
import { useMarketHub } from '@/features/market/hooks/use-market-hub'
import { useThemeStore } from '@/lib/theme'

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
  // Live FX rates for display-currency conversion (falls back to the bundled snapshot).
  useFxRates()
  const theme = useThemeStore((s) => s.theme)
  const { t } = useTranslation()

  return (
    <div className="flex min-h-svh flex-col">
      <a
        href="#main-content"
        className="sr-only z-50 rounded-md bg-primary px-3 py-2 text-sm font-medium text-primary-foreground focus:not-sr-only focus:absolute focus:top-2 focus:left-2"
      >
        {t('common.skipToContent')}
      </a>
      <Header hubStatus={hubStatus} />
      {/* Per-user notification hub (unread badge + live list refresh) while signed in. */}
      <NotificationsBridge />
      <main id="main-content" className="mx-auto w-full max-w-7xl flex-1 px-4 py-6">
        <Outlet />
      </main>
      <Footer />
      <Toaster theme={theme} position="top-right" closeButton />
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
  const { t } = useTranslation()

  return (
    <div className="flex flex-col items-center gap-4 py-20 text-center">
      <h1 className="text-2xl font-semibold">{t('common.pageNotFound')}</h1>
      <Link to="/" className={buttonVariants({ variant: 'outline' })}>
        {t('common.backToMarkets')}
      </Link>
    </div>
  )
}
