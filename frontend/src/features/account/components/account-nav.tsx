import { Link, useLocation } from '@tanstack/react-router'
import { Bell, BellRing, FileLock2, Settings, ShieldCheck } from 'lucide-react'
import { useEffect, useRef } from 'react'
import { useTranslation } from 'react-i18next'

import { cn } from '@/lib/utils'

const NAV_ITEMS = [
  { to: '/account/security', key: 'account.nav.security', icon: ShieldCheck },
  { to: '/account/alerts', key: 'account.nav.alerts', icon: BellRing },
  { to: '/account/notifications', key: 'account.nav.notifications', icon: Bell },
  { to: '/account/profile', key: 'account.nav.profile', icon: Settings },
  { to: '/account/privacy', key: 'account.nav.privacy', icon: FileLock2 },
] as const

/**
 * Account area navigation: sidebar on desktop, horizontally scrollable tabs on
 * mobile (Binance-style settings shell). Active item carries a small amber tick
 * — the only brand color in the rail. One component, two renderings, same a11y
 * semantics. On a phone the active tab is centred on arrival and a soft fade on
 * the right edge says "there are more tabs this way".
 */
export function AccountNav() {
  const { t } = useTranslation()
  const { pathname } = useLocation()
  const mobileNavRef = useRef<HTMLElement>(null)

  // /account/profile sits last: without this a 390px phone opens on "Bảo mật"
  // and the selected tab is off-screen with no hint that it exists.
  useEffect(() => {
    const nav = mobileNavRef.current
    if (!nav) return
    const active = nav.querySelector<HTMLElement>('.active')
    if (!active) return
    const navRect = nav.getBoundingClientRect()
    const activeRect = active.getBoundingClientRect()
    nav.scrollLeft +=
      activeRect.left - navRect.left - (navRect.width - activeRect.width) / 2
  }, [pathname])

  return (
    <>
      <nav aria-label={t('account.nav.label')} className="hidden w-56 shrink-0 md:block">
        <p className="px-3 pt-1 pb-2 text-xs font-medium text-muted-foreground">
          {t('account.nav.heading')}
        </p>
        <ul className="flex flex-col gap-0.5">
          {NAV_ITEMS.map(({ to, key, icon: Icon }) => (
            <li key={to}>
              <Link
                to={to}
                className="group relative flex items-center gap-2.5 rounded-lg px-3 py-2 text-sm text-muted-foreground transition-colors hover:bg-accent hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none [&.active]:bg-accent [&.active]:font-medium [&.active]:text-foreground"
              >
                {/* Amber tick on the active item (nav indicator, not a card border) */}
                <span
                  aria-hidden
                  className="absolute top-1/2 left-0 h-4 w-0.5 -translate-y-1/2 rounded-full bg-primary opacity-0 transition-opacity group-[.active]:opacity-100"
                />
                <Icon aria-hidden className="size-4 shrink-0" />
                {t(key)}
              </Link>
            </li>
          ))}
        </ul>
      </nav>

      <div className="relative -mx-4 md:hidden">
        <nav
          ref={mobileNavRef}
          aria-label={t('account.nav.label')}
          className="flex gap-1 overflow-x-auto border-b px-4 pb-2 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden"
        >
          {NAV_ITEMS.map(({ to, key, icon: Icon }) => (
            <Link
              key={to}
              to={to}
              className={cn(
                'relative flex shrink-0 items-center gap-1.5 rounded-lg px-3 py-2.5 text-sm whitespace-nowrap text-muted-foreground transition-colors hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none',
                '[&.active]:font-medium [&.active]:text-foreground',
              )}
            >
              <Icon aria-hidden className="size-4 shrink-0" />
              {t(key)}
              {/* Amber underline tick on the active mobile tab */}
              <span
                aria-hidden
                className="absolute inset-x-3 bottom-0.5 h-0.5 rounded-full bg-primary opacity-0 transition-opacity [.active_&]:opacity-100"
              />
            </Link>
          ))}
        </nav>
        {/* Soft right edge: more tabs live beyond the visible strip. */}
        <span
          aria-hidden
          className="pointer-events-none absolute inset-y-0 right-0 w-8 bg-gradient-to-l from-background to-transparent"
        />
      </div>
    </>
  )
}
