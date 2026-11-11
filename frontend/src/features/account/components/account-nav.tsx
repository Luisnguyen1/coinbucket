import { Link } from '@tanstack/react-router'
import { Bell, FileLock2, IdCard, KeyRound, Settings, ShieldCheck } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { cn } from '@/lib/utils'

const NAV_ITEMS = [
  { to: '/account/security', key: 'account.nav.security', icon: ShieldCheck },
  { to: '/account/api-keys', key: 'account.nav.apiKeys', icon: KeyRound },
  { to: '/account/kyc', key: 'account.nav.kyc', icon: IdCard },
  { to: '/account/notifications', key: 'account.nav.notifications', icon: Bell },
  { to: '/account/profile', key: 'account.nav.profile', icon: Settings },
  { to: '/account/privacy', key: 'account.nav.privacy', icon: FileLock2 },
] as const

/**
 * Account area navigation: sidebar on desktop, horizontally scrollable tabs on mobile
 * (Binance-style settings shell). One component, two renderings, same a11y semantics.
 */
export function AccountNav() {
  const { t } = useTranslation()

  return (
    <>
      <nav aria-label={t('account.nav.label')} className="hidden w-56 shrink-0 md:block">
        <p className="px-3 pt-1 pb-2 text-sm font-medium">{t('account.nav.heading')}</p>
        <ul className="flex flex-col gap-0.5">
          {NAV_ITEMS.map(({ to, key, icon: Icon }) => (
            <li key={to}>
              <Link
                to={to}
                className="flex items-center gap-2.5 rounded-lg px-3 py-2 text-sm text-muted-foreground transition-colors hover:bg-accent hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none [&.active]:bg-accent [&.active]:font-medium [&.active]:text-foreground"
              >
                <Icon aria-hidden className="size-4 shrink-0" />
                {t(key)}
              </Link>
            </li>
          ))}
        </ul>
      </nav>

      <nav
        aria-label={t('account.nav.label')}
        className="-mx-4 flex gap-1 overflow-x-auto border-b px-4 pb-2 md:hidden"
      >
        {NAV_ITEMS.map(({ to, key, icon: Icon }) => (
          <Link
            key={to}
            to={to}
            className={cn(
              'flex shrink-0 items-center gap-1.5 rounded-lg px-3 py-1.5 text-sm text-muted-foreground transition-colors hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none',
              '[&.active]:bg-accent [&.active]:font-medium [&.active]:text-foreground',
            )}
          >
            <Icon aria-hidden className="size-4 shrink-0" />
            {t(key)}
          </Link>
        ))}
      </nav>
    </>
  )
}
