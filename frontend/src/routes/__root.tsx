import type { QueryClient } from '@tanstack/react-query'
import { ReactQueryDevtools } from '@tanstack/react-query-devtools'
import type { ErrorComponentProps } from '@tanstack/react-router'
import {
  createRootRouteWithContext,
  HeadContent,
  Link,
  Outlet,
  useRouter,
  useRouterState,
} from '@tanstack/react-router'
import { TanStackRouterDevtools } from '@tanstack/react-router-devtools'
import { useEffect } from 'react'
import { useTranslation } from 'react-i18next'
import { Toaster } from 'sonner'

import { Footer } from '@/components/layout/footer'
import { Header } from '@/components/layout/header'
import { Button, buttonVariants } from '@/components/ui/button'
import { NotificationsBridge } from '@/features/account/components/notifications-bridge'
import { AiAnalystDrawer } from '@/features/analysis/components/ai-analyst-drawer'
import type { AnalysisMethodology } from '@/features/analysis/types'
import { useAiDrawer } from '@/features/analysis/use-ai-drawer'
import { useFxRates } from '@/features/market/api/market-api'
import { useMarketHub } from '@/features/market/hooks/use-market-hub'
import { DEFAULT_DESCRIPTION, DEFAULT_TITLE, seoMeta } from '@/lib/seo'
import { useThemeStore } from '@/lib/theme'
import { cn } from '@/lib/utils'
import { MarketHubContext } from '@/features/market/hooks/market-hub-context'

export type RouterContext = {
  queryClient: QueryClient
  /** Reads current auth state at navigation time (used by protected routes' beforeLoad). */
  isAuthenticated: () => boolean
}

export const Route = createRootRouteWithContext<RouterContext>()({
  // Site-wide head defaults; child routes override via their own head() + seoMeta().
  head: () => seoMeta({ title: DEFAULT_TITLE, description: DEFAULT_DESCRIPTION }),
  component: RootLayout,
  notFoundComponent: NotFound,
  errorComponent: RouteError,
})

function RootLayout() {
  const { status: hubStatus, hub } = useMarketHub()
  // Live FX rates for display-currency conversion (falls back to the bundled snapshot).
  useFxRates()
  const theme = useThemeStore((s) => s.theme)
  const { t } = useTranslation()
  // Auth screens are full-bleed Persuade moments with their own brand chrome:
  // no site header, main padding, or footer (the layout links back to Markets).
  const pathname = useRouterState({ select: (s) => s.location.pathname })
  // Every auth screen owns its chrome (brand row + language switch); no site header/footer.
  const bareShell =
    pathname === '/login' ||
    pathname === '/register' ||
    pathname === '/forgot-password' ||
    pathname === '/reset-password' ||
    pathname === '/verify-email'

  // index.html carries static SEO fallbacks for crawlers that never run JS; once the
  // router's head() is live, drop the duplicates so exactly one copy of each tag remains.
  useEffect(() => {
    document.querySelectorAll('head [data-seo-fallback]').forEach((element) => element.remove())
  }, [])

  // Keep the browser chrome (mobile address bar) in the active theme — the static
  // meta in index.html is dark-only, and the media-query variant cannot follow the
  // in-app theme toggle, so sync it from the resolved theme instead.
  useEffect(() => {
    const meta = document.querySelector<HTMLMetaElement>('meta[name="theme-color"]')
    if (meta) meta.content = theme === 'dark' ? '#0b0e11' : '#fafbfc'
  }, [theme])

  // Global custom event bridge so Header ("Hỏi AI") or any widget can open the AI drawer.
  useEffect(() => {
    const onOpenAiDrawer = (event: Event) => {
      const detail = (
        event as CustomEvent<{ slugs?: string[]; methodology?: AnalysisMethodology }>
      ).detail
      useAiDrawer.getState().openWith(detail?.slugs, detail?.methodology)
    }
    window.addEventListener('coinbucket:open-ai-drawer', onOpenAiDrawer)
    return () => window.removeEventListener('coinbucket:open-ai-drawer', onOpenAiDrawer)
  }, [])

  return (
    <MarketHubContext.Provider value={hub}>
      <HeadContent />
      <div className="flex min-h-svh flex-col">
        {/* Single ambient brand glow per page (DESIGN.md): dark theme only, page top. */}
        <div aria-hidden className="ambient-glow" />
        {bareShell ? (
          <Outlet />
        ) : (
          <>
            <a
              href="#main-content"
              className="sr-only z-[60] rounded-lg bg-primary px-4 py-2 text-sm font-medium text-primary-foreground focus:not-sr-only focus:absolute focus:top-3 focus:left-3 focus:shadow-overlay focus:outline-none"
            >
              {t('common.skipToContent')}
            </a>
            <Header hubStatus={hubStatus} />
            {/* Per-user notification hub (unread badge + live list refresh) while signed in. */}
            <NotificationsBridge />
            <main
              id="main-content"
              className="mx-auto w-full max-w-7xl flex-1 scroll-mt-20 px-4 py-6 sm:py-8"
            >
              <Outlet />
            </main>
            <Footer />
          </>
        )}
        <AiAnalystDrawer />
        <Toaster theme={theme} position="top-right" closeButton />
        {import.meta.env.DEV && (
          <>
            <ReactQueryDevtools buttonPosition="bottom-left" />
            <TanStackRouterDevtools position="bottom-right" />
          </>
        )}
      </div>
    </MarketHubContext.Provider>
  )
}

function NotFound() {
  const { t } = useTranslation()

  return (
    <div className="enter-up flex flex-col items-center gap-4 py-20 text-center">
      <h1 className="text-2xl font-semibold tracking-tight">{t('common.pageNotFound')}</h1>
      <Link to="/" className={cn(buttonVariants({ variant: 'outline' }), 'enter-up enter-delay-1')}>
        {t('common.backToMarkets')}
      </Link>
    </div>
  )
}

/**
 * Route-level failure (render or loader error): name the problem, offer a retry that
 * re-runs the router, and a way back. The raw message is dev-only — never user copy.
 */
function RouteError({ error, reset }: ErrorComponentProps) {
  const { t } = useTranslation()
  const router = useRouter()
  const message = error instanceof Error ? error.message : String(error ?? '')

  return (
    <div className="enter-up mx-auto flex max-w-md flex-col items-center gap-3 py-20 text-center">
      <h1 className="text-2xl font-semibold tracking-tight">{t('common.loadErrorTitle')}</h1>
      <p className="text-sm leading-relaxed text-muted-foreground">{t('common.loadErrorBody')}</p>
      {import.meta.env.DEV && message ? (
        <p className="max-w-full overflow-x-auto text-xs text-destructive">{message}</p>
      ) : null}
      <div className="flex flex-wrap items-center justify-center gap-2">
        <Button
          onClick={() => {
            reset?.()
            void router.invalidate()
          }}
        >
          {t('common.retry')}
        </Button>
        <Link to="/" className={buttonVariants({ variant: 'outline' })}>
          {t('common.backToMarkets')}
        </Link>
      </div>
    </div>
  )
}
