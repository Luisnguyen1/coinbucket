import { Link } from '@tanstack/react-router'
import { Coins } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { LanguageInlineSwitcher } from '@/components/layout/language-switcher'
import { useAuthStore } from '@/features/auth/store'

/** Core research & account routes, mirroring the non-custodial header grouping. */
const PRODUCT_LINKS = [
  { to: '/', key: 'nav.markets' },
  { to: '/insights', key: 'nav.insights' },
  { to: '/screener', key: 'nav.screener' },
  { to: '/compare', key: 'nav.compare' },
  { to: '/analyst', key: 'nav.analyst' },
  { to: '/watchlist', key: 'nav.watchlist' },
] as const

const SERVICE_LINKS = [
  { to: '/account/alerts', key: 'nav.alerts' },
] as const

/** Sign-in links only make sense for a visitor; the columns keep their other items. */
const GUEST_ONLY_LINKS = [
  { to: '/login', key: 'nav.login' },
  { to: '/register', key: 'nav.register' },
] as const

/** Literal keys only — typed i18next rejects bare `string`. */
type FooterLinkKey =
  | (typeof PRODUCT_LINKS)[number]['key']
  | (typeof SERVICE_LINKS)[number]['key']
  | (typeof GUEST_ONLY_LINKS)[number]['key']

const footerLinkClass =
  'w-fit text-sm text-muted-foreground transition-colors duration-150 hover:text-foreground'

function FooterColumn({
  label,
  links,
}: {
  label: string
  links: ReadonlyArray<{ to: string; key: FooterLinkKey }>
}) {
  return (
    <nav aria-label={label} className="flex flex-col gap-3">
      <span className="text-xs font-medium text-muted-foreground">{label}</span>
      {links.map(({ to, key }) => (
        <FooterLink key={to} to={to} label={key} />
      ))}
    </nav>
  )
}

function FooterLink({ to, label }: { to: string; label: FooterLinkKey }) {
  const { t } = useTranslation()
  return (
    <Link to={to} className={footerLinkClass}>
      {t(label)}
    </Link>
  )
}

/**
 * App-shell footer: brand block with the informational-use disclaimer, two quiet
 * link columns (existing routes only), language switch, and the copyright bar.
 */
export function Footer() {
  const { t } = useTranslation()
  const isAuthenticated = useAuthStore((s) => s.status === 'authenticated')
  const serviceLinks: ReadonlyArray<{ to: string; key: FooterLinkKey }> = isAuthenticated
    ? SERVICE_LINKS
    : [...SERVICE_LINKS, ...GUEST_ONLY_LINKS]

  return (
    <footer className="border-t">
      <div className="mx-auto max-w-7xl px-4 py-10 sm:py-12">
        <div className="grid gap-10 sm:grid-cols-2 lg:grid-cols-[1.6fr_1fr_1fr_auto] lg:gap-8">
          {/* Brand block carries the legal line; it is the widest column. */}
          <div className="flex max-w-md flex-col gap-3">
            <Link to="/" className="flex w-fit items-center gap-2.5">
              <span
                aria-hidden
                className="flex size-6 items-center justify-center rounded-md bg-primary text-primary-foreground"
              >
                <Coins className="size-3.5" />
              </span>
              <span className="text-sm font-semibold tracking-tight">CoinBucket</span>
            </Link>
            <p className="text-xs leading-relaxed text-muted-foreground">
              {t('footer.disclaimer')}
            </p>
          </div>

          <FooterColumn label={t('footer.product')} links={PRODUCT_LINKS} />
          <FooterColumn label={t('footer.services')} links={serviceLinks} />

          <div className="flex flex-col gap-3">
            <span className="text-xs font-medium text-muted-foreground">
              {t('common.language')}
            </span>
            <LanguageInlineSwitcher />
          </div>
        </div>

        <div className="mt-10 border-t pt-6">
          <p className="text-xs text-muted-foreground">
            {t('footer.copyright', { year: new Date().getFullYear() })}
          </p>
        </div>
      </div>
    </footer>
  )
}
