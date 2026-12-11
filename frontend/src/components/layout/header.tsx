import { Link, useRouterState } from '@tanstack/react-router'
import { ArrowLeftRight, ChevronDown, Coins, Menu, PieChart, Wallet, X } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { NotificationsBell } from '@/features/account/components/notifications-bell'
import { UserMenu } from '@/features/auth/components/user-menu'
import { Omnibox } from '@/features/market/components/omnibox'
import { useFeedFreshness } from '@/features/market/hooks/use-feed-freshness'
import { cn } from '@/lib/utils'

import { CurrencySwitcher } from './currency-switcher'
import { LanguageSwitcher } from './language-switcher'
import { ThemeToggle } from './theme-toggle'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'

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
function LiveIndicator() {
  const { t } = useTranslation()
  const { status, lastUpdatedAt, now } = useFeedFreshness()
  const label =
    status === 'stale'
      ? t('nav.status.stale', { defaultValue: 'Delayed' })
      : t(STATUS_KEYS[status])
  const tooltip =
    lastUpdatedAt === null
      ? t('common.liveFeed')
      : t('nav.status.lastUpdated', {
          seconds: Math.max(0, Math.round((now - lastUpdatedAt) / 1000)),
          defaultValue: 'Cập nhật lần cuối {{seconds}} giây trước',
        })

  return (
    <span
      role="status"
      aria-label={`${t('common.liveFeed')}: ${label}`}
      className="inline-flex items-center gap-1.5 text-xs text-muted-foreground"
      title={tooltip}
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
            status === 'stale' && 'bg-orange-500',
            (status === 'connecting' || status === 'reconnecting') &&
              'bg-primary motion-safe:animate-pulse',
          )}
        />
      </span>
      {/* Label is desktop-only; the dot keeps live status visible on mobile. */}
      <span className="hidden sm:inline">{label}</span>
    </span>
  )
}

/** Existing routes only — no placeholder entries for unshipped pages. */
const NAV_ITEMS = [
  { to: '/', key: 'nav.markets', exact: true },
  { to: '/watchlist', key: 'nav.watchlist', exact: false },
  { to: '/trade/$pair', params: { pair: 'btcusdt' }, key: 'nav.trade', prefix: '/trade' },
  { to: '/assets', key: 'nav.assets', prefix: '/assets' },
] as const

/**
 * Money pages grouped under "More" so the desktop row stays single-line:
 * wallet (deposit/withdraw), portfolio (value tracking), convert (instant swap).
 */
const MORE_ITEMS = [
  { to: '/wallet', key: 'nav.wallet', prefix: '/wallet', icon: Wallet },
  { to: '/portfolio', key: 'nav.portfolio', prefix: '/portfolio', icon: PieChart },
  { to: '/convert', key: 'nav.convert', prefix: '/convert', icon: ArrowLeftRight },
] as const

type NavItem = (typeof NAV_ITEMS)[number] | (typeof MORE_ITEMS)[number]

function isNavItemActive(item: NavItem, pathname: string): boolean {
  // Items without `prefix` are the exact/prefix-matched top-level entries, so the
  // remaining union always carries `exact` (a trailing fallback would be `never`).
  if ('prefix' in item) return pathname.startsWith(item.prefix)
  return item.exact ? pathname === item.to : pathname.startsWith(item.to)
}

/**
 * Desktop nav: full header height so the `.nav-link` underline bar (see index.css)
 * meets the header's bottom border — draws in on hover, persists amber on the
 * active route or while the "More" dropdown is open.
 */
const navLinkClass =
  'nav-link inline-flex h-14 items-center px-3 text-sm text-muted-foreground transition-colors duration-150 hover:text-foreground [&.active]:font-medium [&.active]:text-foreground aria-[current=page]:font-medium aria-[current=page]:text-foreground'

/* Mobile menu rows: bordered list, active row earns weight + an amber marker dot. */
const mobileLinkClass =
  'flex items-center gap-2 border-b py-3.5 text-[15px] text-muted-foreground transition-colors duration-150 last:border-0 hover:text-foreground aria-[current=page]:font-medium aria-[current=page]:text-foreground'

export function Header() {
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
    const desktop = window.matchMedia('(min-width: 40rem)')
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
      <div className="mx-auto flex h-14 max-w-7xl items-center gap-4 px-4 sm:gap-6">
        {/* Brand mark: amber tile + wordmark (the tile is the icon carrier, not decoration). */}
        <Link to="/" className="flex shrink-0 items-center gap-2.5">
          <span
            aria-hidden
            className="flex size-7 items-center justify-center rounded-lg bg-primary text-primary-foreground"
          >
            <Coins className="size-4" />
          </span>
          <span className="text-[15px] font-semibold tracking-tight">CoinBucket</span>
        </Link>

        <nav className="hidden items-center gap-1 sm:flex" aria-label={t('nav.primary')}>
          {NAV_ITEMS.map((item) => (
            <Link
              key={item.to}
              to={item.to}
              params={'params' in item ? item.params : undefined}
              className={navLinkClass}
              activeOptions={{ exact: 'exact' in item ? item.exact : false }}
              aria-current={
                'prefix' in item && pathname.startsWith(item.prefix) ? 'page' : undefined
              }
            >
              {t(item.key)}
            </Link>
          ))}
          <DropdownMenu>
            <DropdownMenuTrigger
              className={cn(
                navLinkClass,
                'gap-1 data-[state=open]:font-medium data-[state=open]:text-foreground data-[state=open]:[&_svg]:rotate-180',
                MORE_ITEMS.some((item) => pathname.startsWith(item.prefix)) &&
                  'font-medium text-foreground',
              )}
            >
              {t('nav.more')}
              <ChevronDown aria-hidden className="size-3.5 transition-transform duration-150" />
            </DropdownMenuTrigger>
            <DropdownMenuContent align="start">
              {MORE_ITEMS.map(({ to, key, icon: Icon }) => (
                <DropdownMenuItem key={to} asChild>
                  <Link to={to} className="flex items-center gap-2">
                    <Icon aria-hidden className="size-4" />
                    {t(key)}
                  </Link>
                </DropdownMenuItem>
              ))}
            </DropdownMenuContent>
          </DropdownMenu>
        </nav>

        <div className="ml-auto flex items-center gap-1 sm:gap-2">
          <LiveIndicator />
          <Omnibox />
          <div className="hidden items-center gap-1 sm:flex">
            <CurrencySwitcher />
            <LanguageSwitcher />
            <ThemeToggle />
            <NotificationsBell />
          </div>
          <div className="hidden sm:block">
            <UserMenu />
          </div>
          <button
            type="button"
            className="inline-flex size-9 items-center justify-center rounded-md text-muted-foreground transition-colors duration-150 hover:bg-accent hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none sm:hidden"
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
          className="fixed inset-x-0 bottom-0 top-14 z-40 overflow-y-auto bg-background sm:hidden"
        >
          <div className="mx-auto flex max-w-7xl flex-col gap-5 px-4 py-5">
            <nav className="enter-up flex flex-col" aria-label={t('nav.primary')}>
              {NAV_ITEMS.map((item) => (
                <Link
                  key={item.to}
                  to={item.to}
                  params={'params' in item ? item.params : undefined}
                  className={mobileLinkClass}
                  activeOptions={{ exact: 'exact' in item ? item.exact : false }}
                  aria-current={isNavItemActive(item, pathname) ? 'page' : undefined}
                  onClick={() => setMenuOpen(false)}
                >
                  {t(item.key)}
                  {isNavItemActive(item, pathname) && (
                    <span aria-hidden className="ml-auto size-1.5 shrink-0 rounded-full bg-primary" />
                  )}
                </Link>
              ))}
              {MORE_ITEMS.map(({ to, key, icon: Icon }) => (
                <Link
                  key={to}
                  to={to}
                  className={mobileLinkClass}
                  aria-current={pathname.startsWith(to) ? 'page' : undefined}
                  onClick={() => setMenuOpen(false)}
                >
                  <Icon aria-hidden className="size-4" />
                  {t(key)}
                  {pathname.startsWith(to) && (
                    <span aria-hidden className="ml-auto size-1.5 shrink-0 rounded-full bg-primary" />
                  )}
                </Link>
              ))}
            </nav>
            <div className="enter-up enter-delay-1 flex items-center justify-between">
              <LiveIndicator  />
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
