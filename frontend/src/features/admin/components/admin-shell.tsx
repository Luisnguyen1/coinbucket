import { useEffect, useState } from 'react'
import { Link, Outlet } from '@tanstack/react-router'
import {
  ArrowLeft,
  Coins,
  LayoutDashboard,
  Menu,
  PanelLeftClose,
  PanelLeftOpen,
  ScrollText,
  ShieldCheck,
  SlidersHorizontal,
  Users,
  X,
} from 'lucide-react'
import { useTranslation } from 'react-i18next'
import { useQuery } from '@tanstack/react-query'

import { LanguageSwitcher } from '@/components/layout/language-switcher'
import { ThemeToggle } from '@/components/layout/theme-toggle'
import { Badge } from '@/components/ui/badge'
import { adminQueries } from '@/features/admin/api/admin-api'
import { cn } from '@/lib/utils'

const SIDEBAR_STORAGE_KEY = 'cb:admin:sidebar-collapsed'

/** Sidebar entries: icon + i18n key + route. `exact` keeps parents inactive on child pages. */
const NAV_ITEMS = [
  { to: '/admin', icon: LayoutDashboard, key: 'admin.nav.dashboard', exact: true },
  { to: '/admin/users', icon: Users, key: 'admin.nav.users', exact: true },
  { to: '/admin/kyc', icon: ShieldCheck, key: 'admin.nav.kyc', exact: true },
  { to: '/admin/audit', icon: ScrollText, key: 'admin.nav.audit', exact: true },
  { to: '/admin/kyc/limits', icon: SlidersHorizontal, key: 'admin.nav.limits', exact: true },
] as const

const navLinkClass =
  'relative flex items-center gap-2.5 rounded-lg px-2.5 py-2 text-sm text-muted-foreground transition-colors hover:bg-accent hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none [&.active]:bg-secondary [&.active]:font-medium [&.active]:text-secondary-foreground'

/**
 * The back-office shell: fixed overlay with its own sidebar + scroll container, so the
 * public app chrome stays mounted underneath without leaking into the console.
 */
export function AdminShell() {
  const { t } = useTranslation()
  const reviewCount = useQuery({
    ...adminQueries.reviewQueue({ status: 'InReview', page: 1, pageSize: 1 }),
    select: (result: { totalCount: number }) => result.totalCount,
  })
  const [collapsed, setCollapsed] = useState(() => {
    try {
      return localStorage.getItem(SIDEBAR_STORAGE_KEY) === '1'
    } catch {
      return false
    }
  })
  const [mobileOpen, setMobileOpen] = useState(false)

  // The portal owns the viewport; stop the public page from scrolling behind it.
  useEffect(() => {
    const previous = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    return () => {
      document.body.style.overflow = previous
    }
  }, [])

  const toggleCollapsed = () => {
    setCollapsed((value) => {
      try {
        localStorage.setItem(SIDEBAR_STORAGE_KEY, value ? '0' : '1')
      } catch {
        // Private mode: collapse still works, it just won't persist.
      }
      return !value
    })
  }

  return (
    <div className="fixed inset-0 z-50 flex bg-background">
      {mobileOpen ? (
        <div
          className="fixed inset-0 z-40 bg-black/60 lg:hidden"
          aria-hidden
          onClick={() => setMobileOpen(false)}
        />
      ) : null}

      <aside
        className={cn(
          'fixed inset-y-0 left-0 z-50 flex shrink-0 flex-col border-r bg-card transition-[width,transform] duration-200 lg:static',
          collapsed ? 'w-[3.75rem]' : 'w-60',
          mobileOpen ? 'translate-x-0' : '-translate-x-full lg:translate-x-0',
        )}
      >
        <div className="flex h-14 items-center gap-2 border-b px-3">
          <Link
            to="/admin"
            className="flex min-w-0 items-center gap-2 rounded-md font-semibold focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
          >
            <span
              aria-hidden
              className="flex size-7 shrink-0 items-center justify-center rounded-lg bg-primary/15 text-primary"
            >
              <Coins className="size-4" />
            </span>
            {!collapsed ? (
              <span className="flex min-w-0 items-center gap-2">
                <span className="truncate">CoinBucket</span>
                <Badge variant="secondary">{t('admin.nav.label')}</Badge>
              </span>
            ) : null}
          </Link>
          <button
            type="button"
            className="ml-auto inline-flex size-8 items-center justify-center rounded-md text-muted-foreground hover:bg-accent hover:text-foreground lg:hidden"
            aria-label={t('admin.nav.closeMenu')}
            onClick={() => setMobileOpen(false)}
          >
            <X aria-hidden className="size-5" />
          </button>
        </div>

        <nav className="flex-1 overflow-y-auto px-2 py-3" aria-label={t('admin.nav.label')}>
          <ul className="flex flex-col gap-0.5">
            {NAV_ITEMS.map(({ to, icon: Icon, key, exact }) => (
              <li key={to}>
                <Link
                  to={to}
                  activeOptions={{ exact }}
                  title={collapsed ? t(key) : undefined}
                  className={cn(navLinkClass, collapsed && 'justify-center px-0')}
                  onClick={() => setMobileOpen(false)}
                >
                  {({ isActive }) => (
                    <>
                      {/* Active tick: one quiet amber dot — the console's only flourish. */}
                      <span
                        aria-hidden
                        className={cn(
                          'absolute top-1/2 left-0 size-1.5 -translate-y-1/2 rounded-full bg-primary transition-opacity',
                          collapsed && 'left-0.5',
                          isActive ? 'opacity-100' : 'opacity-0',
                        )}
                      />
                      <Icon
                        aria-hidden
                        className={cn(
                          'size-4 shrink-0 transition-colors',
                          isActive && 'text-primary',
                        )}
                      />
                      {!collapsed ? (
                        <span className="flex min-w-0 items-center gap-2">
                          <span className="truncate">{t(key)}</span>
                          {to === '/admin/kyc' && (reviewCount.data ?? 0) > 0 ? (
                            <Badge variant="secondary" className="ml-auto px-1.5 py-0 text-[10px]">
                              {reviewCount.data}
                            </Badge>
                          ) : null}
                        </span>
                      ) : (
                        <span className="sr-only">{t(key)}</span>
                      )}
                    </>
                  )}
                </Link>
              </li>
            ))}
          </ul>
        </nav>

        <div
          className={cn(
            'flex flex-col gap-1 border-t p-2',
            collapsed ? 'items-center' : 'items-stretch',
          )}
        >
          <Link
            to="/"
            className={cn(navLinkClass, collapsed && 'justify-center px-0')}
            title={collapsed ? t('admin.nav.backToApp') : undefined}
          >
            <ArrowLeft aria-hidden className="size-4 shrink-0" />
            {!collapsed ? <span>{t('admin.nav.backToApp')}</span> : null}
          </Link>
          <div className={cn('flex items-center gap-1', collapsed ? 'flex-col' : 'justify-end')}>
            <LanguageSwitcher />
            <ThemeToggle />
            <button
              type="button"
              className="hidden size-9 items-center justify-center rounded-md text-muted-foreground transition-colors hover:bg-accent hover:text-foreground lg:inline-flex"
              aria-label={collapsed ? t('admin.nav.expand') : t('admin.nav.collapse')}
              onClick={toggleCollapsed}
            >
              {collapsed ? (
                <PanelLeftOpen aria-hidden className="size-4" />
              ) : (
                <PanelLeftClose aria-hidden className="size-4" />
              )}
            </button>
          </div>
        </div>
      </aside>

      <div className="flex h-full min-w-0 flex-1 flex-col">
        {/* Mobile top bar — the sidebar is off-canvas below lg. */}
        <header className="flex h-14 items-center gap-3 border-b bg-background px-4 lg:hidden">
          <button
            type="button"
            className="inline-flex size-9 items-center justify-center rounded-md text-muted-foreground hover:bg-accent hover:text-foreground"
            aria-label={t('admin.nav.openMenu')}
            onClick={() => setMobileOpen(true)}
          >
            <Menu aria-hidden className="size-5" />
          </button>
          <span className="flex items-center gap-2 font-semibold">
            <span
              aria-hidden
              className="flex size-7 shrink-0 items-center justify-center rounded-lg bg-primary/15 text-primary"
            >
              <Coins className="size-4" />
            </span>
            CoinBucket
            <Badge variant="secondary">{t('admin.nav.label')}</Badge>
          </span>
        </header>

        <main
          id="admin-content"
          className="h-full overflow-y-auto"
          aria-label={t('admin.nav.label')}
        >
          <div className="mx-auto flex w-full max-w-6xl flex-col gap-6 px-4 py-6 sm:px-6 lg:py-8">
            <Outlet />
          </div>
        </main>
      </div>
    </div>
  )
}
