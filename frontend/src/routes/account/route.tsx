import { createFileRoute, Outlet, redirect, useLocation } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'

import { AccountNav } from '@/features/account/components/account-nav'
import { EmailVerificationBanner } from '@/features/account/components/email-verification-banner'

export const Route = createFileRoute('/account')({
  // The whole account area is protected — bounce anonymous users to login and back.
  beforeLoad: ({ context, location }) => {
    if (!context.isAuthenticated()) {
      throw redirect({ to: '/login', search: { redirect: location.href } })
    }
  },
  component: AccountLayout,
})

/**
 * Pages that still show the verify-email banner (PICKS #17 — overview and KYC only).
 * `/account` itself redirects to `/account/security`, which is the account overview in
 * this app and whose 2FA card points at "the banner above", so that landing keeps it.
 */
const BANNER_PATHS = new Set(['/account', '/account/security', '/account/kyc'])

/** Binance-style settings shell: sidebar on desktop, tabs on mobile, banner + content. */
function AccountLayout() {
  const { t } = useTranslation()
  const { pathname } = useLocation()
  const showBanner = BANNER_PATHS.has(pathname.replace(/\/+$/, '') || '/account')

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-col gap-1">
        <h1 className="text-2xl font-semibold tracking-tight">{t('account.title')}</h1>
        <p className="text-sm text-muted-foreground">{t('account.subtitle')}</p>
      </div>
      {showBanner && <EmailVerificationBanner />}
      <div className="flex flex-col gap-6 md:flex-row md:items-start">
        <AccountNav />
        <div className="min-w-0 flex-1">
          <Outlet />
        </div>
      </div>
    </div>
  )
}
