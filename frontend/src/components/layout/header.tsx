import { Link, useRouterState } from '@tanstack/react-router'
import { Coins, Menu, Sparkles, X } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { NotificationsBell } from '@/features/account/components/notifications-bell'
import { UserMenu } from '@/features/auth/components/user-menu'
import { Omnibox } from '@/features/market/components/omnibox'
import type { HubStatus } from '@/features/market/hooks/use-market-hub'
import { cn } from '@/lib/utils'

import { CurrencySwitcher } from './currency-switcher'
import { LanguageSwitcher } from './language-switcher'
import { ThemeToggle } from './theme-toggle'

const STATUS_KEYS = {
  connecting: 'nav.status.connecting',
  live: 'nav.status.live',
  reconnecting: 'nav.status.reconnecting',
  offline: 'nav.status.offline',
} as const

/**
 * Connection pill: live gets a soft ping halo, connecting states pulse, offline is
 * static. One continuous micro-element for the whole page (motion budget).
 */
function LiveIndicator({ status }: { status: HubStatus }) {
  const { t } = useTranslation()

  return (
    <span
      className="inline-flex shrink-0 items-center gap-1.5 whitespace-nowrap text-xs text-muted-foreground"
      title={t('common.liveFeed')}
    >
      <span className="relative flex size-2 shrink-0">
        {status === 'live' && (
          <span
            aria-hidden
            className="absolute inline-flex h-full w-full animate-ping rounded-full bg-up opacity-50 motion-reduce:hidden"
          />
        )}
        <span
          aria-hidden
          className={cn(
            'relative inline-flex size-2 rounded-full',
            status === 'offline' && 'bg-down',
            status === 'live' && 'bg-up',
            (status === 'connecting' || status === 'reconnecting') &&
              'bg-primary motion-safe:animate-pulse',
          )}
        />
      </span>
      {/* Label is wide-desktop-only; the dot + tooltip keeps live status visible. */}
      <span className="hidden 2xl:inline">{t(STATUS_KEYS[status])}</span>
    </span>
  )
}

type NavItem = {
  to: string
  key:
    | 'nav.markets'
    | 'nav.insights'
    | 'nav.screener'
    | 'nav.compare'
    | 'nav.analyst'
    | 'nav.watchlist'
  exact?: boolean
  prefix?: string
}

/** Core research, market intelligence, screener, comparison, AI analyst, and watchlist navigation (non-custodial). */
const NAV_ITEMS: ReadonlyArray<NavItem> = [
  { to: '/', key: 'nav.markets', exact: true },
  { to: '/insights', key: 'nav.insights', prefix: '/insights' },
  { to: '/screener', key: 'nav.screener', prefix: '/screener' },
  { to: '/compare', key: 'nav.compare', prefix: '/compare' },
  { to: '/analyst', key: 'nav.analyst', prefix: '/analyst' },
  { to: '/watchlist', key: 'nav.watchlist', exact: false },
]

function isNavItemActive(item: NavItem, pathname: string): boolean {
  if (item.prefix) return pathname.startsWith(item.prefix)
  return item.exact ? pathname === item.to : pathname.startsWith(item.to)
}

function openAiDrawer() {
  window.dispatchEvent(new CustomEvent('coinbucket:open-ai-drawer'))
}

/**
 * Desktop nav: full header height so the `.nav-link` underline bar (see index.css)
 * meets the header's bottom border — draws in on hover, persists amber on the
 * active route or while the "More" dropdown is open.
 */
const navLinkClass =
  'nav-link inline-flex h-14 shrink-0 items-center whitespace-nowrap px-2 text-[13px] text-muted-foreground transition-colors duration-150 hover:text-foreground [&.active]:font-medium [&.active]:text-foreground aria-[current=page]:font-medium aria-[current=page]:text-foreground'

/* Mobile menu rows: bordered list, active row earns weight + an amber marker dot. */
const mobileLinkClass =
  'flex items-center gap-2 border-b py-3.5 text-[15px] text-muted-foreground transition-colors duration-150 last:border-0 hover:text-foreground aria-[current=page]:font-medium aria-[current=page]:text-foreground'

export function Header({ hubStatus }: { hubStatus: HubStatus }) {
  const { t } = useTranslation()
  const [menuOpen, setMenuOpen] = useState(false)
  // "Trade" points at the default pair but must highlight for ANY pair route.
  const pathname = useRouterState({ select: (state) => state.location.pathname })

  // Full-screen menu: lock body scroll while open, close on Escape, and auto-close
  // if the viewport grows past the mobile breakpoint (sm = 40rem) so the lock
  // never outlives the visible panel.
  useEffect(() => {
    if (!menuOpen) return
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setMenuOpen(false)
    }
    const desktop = window.matchMedia('(min-width: 64rem)')
    const onDesktop = (event: MediaQueryListEvent) => {
      if (event.matches) setMenuOpen(false)
    }
    document.addEventListener('keydown', onKeyDown)
    desktop.addEventListener('change', onDesktop)
    document.body.style.overflow = 'hidden'
    return () => {
      document.removeEventListener('keydown', onKeyDown)
      desktop.removeEventListener('change', onDesktop)
      document.body.style.overflow = ''
    }
  }, [menuOpen])

  return (
    <header className="sticky top-0 z-40 border-b bg-background/80 backdrop-blur">
      <div className="mx-auto flex h-14 max-w-7xl items-center gap-2 px-4 lg:gap-3">
        {/* Brand mark: amber tile + wordmark (the tile is the icon carrier, not decoration). */}
        <Link to="/" className="flex shrink-0 items-center gap-2">
          <span
            aria-hidden
            className="flex size-7 items-center justify-center rounded-lg bg-primary text-primary-foreground"
          >
            <Coins className="size-4" />
          </span>
          <span className="text-[15px] font-semibold tracking-tight">CoinBucket</span>
        </Link>

        <nav className="hidden items-center gap-0.5 lg:flex" aria-label={t('nav.primary')}>
          {NAV_ITEMS.map((item) => (
            <Link
              key={item.to}
              to={item.to}
              className={navLinkClass}
              activeOptions={{ exact: item.exact ?? false }}
              aria-current={
                item.prefix && pathname.startsWith(item.prefix) ? 'page' : undefined
              }
            >
              {t(item.key)}
            </Link>
          ))}
        </nav>

        <div className="ml-auto flex shrink-0 items-center gap-1 lg:gap-1.5">
          <LiveIndicator status={hubStatus} />
          <Omnibox />
          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={openAiDrawer}
            aria-label={t('nav.askAi')}
            className="h-8 shrink-0 gap-1.5 border-primary/35 px-2 text-xs font-medium hover:border-primary/60"
          >
            <Sparkles aria-hidden className="size-3.5 text-link" />
            <span className="hidden xl:inline">{t('nav.askAi')}</span>
          </Button>
          <div className="hidden items-center gap-0.5 lg:flex">
            <CurrencySwitcher />
            <LanguageSwitcher />
            <ThemeToggle />
            <NotificationsBell />
          </div>
          <div className="hidden lg:block">
            <UserMenu />
          </div>
          <button
            type="button"
            className="inline-flex size-9 items-center justify-center rounded-md text-muted-foreground transition-colors duration-150 hover:bg-accent hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none lg:hidden"
            aria-label={menuOpen ? t('nav.closeMenu') : t('nav.openMenu')}
            aria-expanded={menuOpen}
            aria-controls="mobile-menu"
            onClick={() => setMenuOpen((open) => !open)}
          >
            {menuOpen ? (
              <X aria-hidden className="size-5" />
            ) : (
              <Menu aria-hidden className="size-5" />
            )}
          </button>
        </div>
      </div>

      {/* Full-screen mobile sheet under the header bar; content staggers in on open
          (enter-up + delays; disabled under prefers-reduced-motion). */}
      {menuOpen && (
        <div
          id="mobile-menu"
          className="fixed inset-x-0 bottom-0 top-14 z-40 overflow-y-auto bg-background lg:hidden"
        >
          <div className="mx-auto flex max-w-7xl flex-col gap-5 px-4 py-5">
            <nav className="enter-up flex flex-col" aria-label={t('nav.primary')}>
              {NAV_ITEMS.map((item) => (
                <Link
                  key={item.to}
                  to={item.to}
                  className={mobileLinkClass}
                  activeOptions={{ exact: item.exact ?? false }}
                  aria-current={isNavItemActive(item, pathname) ? 'page' : undefined}
                  onClick={() => setMenuOpen(false)}
                >
                  {t(item.key)}
                  {isNavItemActive(item, pathname) && (
                    <span aria-hidden className="ml-auto size-1.5 shrink-0 rounded-full bg-primary" />
                  )}
                </Link>
              ))}
            </nav>
            <div className="enter-up enter-delay-1 flex items-center justify-between">
              <LiveIndicator status={hubStatus} />
              <div className="flex items-center gap-1">
                <CurrencySwitcher />
                <LanguageSwitcher />
                <ThemeToggle />
                <NotificationsBell />
              </div>
            </div>
            <div className="enter-up enter-delay-2">
              <UserMenu />
            </div>
          </div>
        </div>
      )}
    </header>
  )
}
