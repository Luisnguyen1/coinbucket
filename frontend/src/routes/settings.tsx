import { createFileRoute, Link, Outlet, redirect } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'

export const Route = createFileRoute('/settings')({
  // Protected area: bounce anonymous users to login and come back afterwards.
  beforeLoad: ({ context, location }) => {
    if (!context.isAuthenticated()) {
      throw redirect({ to: '/login', search: { redirect: location.href } })
    }
  },
  component: SettingsLayout,
})

const navLinkClass = 'rounded-md px-3 py-2 text-sm text-muted-foreground hover:bg-accent'

function SettingsLayout() {
  const { t } = useTranslation()

  return (
    <div className="flex flex-col gap-6 md:flex-row">
      <aside className="flex shrink-0 flex-col gap-3 md:w-56">
        <h1 className="text-xl font-semibold tracking-tight">{t('settings.title')}</h1>
        <nav className="grid gap-1">
          <Link
            to="/settings/profile"
            className={navLinkClass}
            activeProps={{ className: `${navLinkClass} bg-accent font-medium text-foreground` }}
          >
            {t('settings.profile.nav')}
          </Link>
          <Link
            to="/settings/sessions"
            className={navLinkClass}
            activeProps={{ className: `${navLinkClass} bg-accent font-medium text-foreground` }}
          >
            {t('settings.sessions.nav')}
          </Link>
          <Link
            to="/settings/login-history"
            className={navLinkClass}
            activeProps={{ className: `${navLinkClass} bg-accent font-medium text-foreground` }}
          >
            {t('settings.loginHistory.nav')}
          </Link>
          <Link
            to="/settings/api-keys"
            className={navLinkClass}
            activeProps={{ className: `${navLinkClass} bg-accent font-medium text-foreground` }}
          >
            {t('account.nav.apiKeys')}
          </Link>
        </nav>
        <p className="text-xs text-muted-foreground">{t('settings.sidebarHint')}</p>
      </aside>
      <div className="min-w-0 flex-1">
        <Outlet />
      </div>
    </div>
  )
}
