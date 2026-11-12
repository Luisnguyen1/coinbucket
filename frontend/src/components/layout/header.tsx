import { Link, useRouterState } from '@tanstack/react-router'
import { ChevronDown, Coins, Menu, Wallet, X } from 'lucide-react'
import { useState } from 'react'
import { useTranslation } from 'react-i18next'

import { NotificationsBell } from '@/features/account/components/notifications-bell'
import { UserMenu } from '@/features/auth/components/user-menu'
import type { HubStatus } from '@/features/market/hooks/use-market-hub'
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

function LiveIndicator({ status }: { status: HubStatus }) {
  const { t } = useTranslation()

  return (
    <span
      className="inline-flex items-center gap-1.5 text-xs text-muted-foreground"
      title={t('common.liveFeed')}
    >
      <span
        className={cn(
          'size-2 shrink-0 rounded-full',
          status === 'live' && 'animate-pulse bg-up',
          (status === 'connecting' || status === 'reconnecting') && 'animate-pulse bg-primary',
          status === 'offline' && 'bg-down',
        )}
      />
      {/* Label is desktop-only; the dot keeps live status visible on mobile. */}
      <span className="hidden sm:inline">{t(STATUS_KEYS[status])}</span>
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
 * wallet (deposit/withdraw).
 */
const MORE_ITEMS = [
  { to: '/wallet', key: 'nav.wallet', prefix: '/wallet', icon: Wallet },
] as const

const navLinkClass =
  'text-sm text-muted-foreground transition-colors hover:text-foreground [&.active]:font-medium [&.active]:text-foreground aria-[current=page]:font-medium aria-[current=page]:text-foreground'

export function Header({ hubStatus }: { hubStatus: HubStatus }) {
  const { t } = useTranslation()
  const [menuOpen, setMenuOpen] = useState(false)
  // "Trade" points at the default pair but must highlight for ANY pair route.
  const pathname = useRouterState({ select: (state) => state.location.pathname })

  return (
    <header className="sticky top-0 z-40 border-b bg-background/80 backdrop-blur">
      <div className="mx-auto flex h-14 max-w-7xl items-center gap-6 px-4">
        <Link to="/" className="flex items-center gap-2 font-semibold">
          <Coins aria-hidden className="size-5 text-primary" />
          CoinBucket
        </Link>

        <nav className="hidden items-center gap-4 sm:flex" aria-label={t('nav.primary')}>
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
                'inline-flex items-center gap-1 data-[state=open]:font-medium data-[state=open]:text-foreground',
                MORE_ITEMS.some((item) => pathname.startsWith(item.prefix)) &&
                  'font-medium text-foreground',
              )}
            >
              {t('nav.more')}
              <ChevronDown aria-hidden className="size-3.5" />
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
          <LiveIndicator status={hubStatus} />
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
            className="inline-flex size-9 items-center justify-center rounded-md text-muted-foreground transition-colors hover:bg-accent hover:text-foreground sm:hidden"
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

      {menuOpen && (
        <div
          id="mobile-menu"
          className="animate-in border-t duration-200 slide-in-from-top-2 sm:hidden"
        >
          <div className="mx-auto flex max-w-7xl flex-col gap-4 px-4 py-4">
            <nav className="flex flex-col" aria-label={t('nav.primary')}>
              {NAV_ITEMS.map((item) => (
                <Link
                  key={item.to}
                  to={item.to}
                  params={'params' in item ? item.params : undefined}
                  className={cn(navLinkClass, 'border-b py-2.5 last:border-0')}
                  activeOptions={{ exact: 'exact' in item ? item.exact : false }}
                  aria-current={
                    'prefix' in item && pathname.startsWith(item.prefix) ? 'page' : undefined
                  }
                  onClick={() => setMenuOpen(false)}
                >
                  {t(item.key)}
                </Link>
              ))}
              {MORE_ITEMS.map(({ to, key, icon: Icon }) => (
                <Link
                  key={to}
                  to={to}
                  className={cn(navLinkClass, 'flex items-center gap-2 border-b py-2.5')}
                  aria-current={pathname.startsWith(to) ? 'page' : undefined}
                  onClick={() => setMenuOpen(false)}
                >
                  <Icon aria-hidden className="size-4" />
                  {t(key)}
                </Link>
              ))}
            </nav>
            <div className="flex items-center justify-between border-t pt-4">
              <LiveIndicator status={hubStatus} />
              <div className="flex items-center gap-1">
                <CurrencySwitcher />
                <LanguageSwitcher />
                <ThemeToggle />
                <NotificationsBell />
              </div>
            </div>
            <UserMenu />
          </div>
        </div>
      )}
    </header>
  )
}
