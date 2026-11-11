import { Link } from '@tanstack/react-router'
import { Coins } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import { LanguageInlineSwitcher } from '@/components/layout/language-switcher'

/** App-shell footer: product links (existing routes only), disclaimer, language, copyright. */
export function Footer() {
  const { t } = useTranslation()

  return (
    <footer className="border-t">
      <div className="mx-auto flex max-w-7xl flex-col gap-6 px-4 py-8">
        <div className="flex flex-col gap-6 sm:flex-row sm:items-start sm:justify-between">
          <div className="flex max-w-md flex-col gap-2">
            <Link to="/" className="flex w-fit items-center gap-2 text-sm font-semibold">
              <Coins aria-hidden className="size-4 text-primary" />
              CoinBucket
            </Link>
            <p className="text-xs leading-relaxed text-muted-foreground">
              {t('footer.disclaimer')}
            </p>
          </div>

          <div className="flex flex-col gap-6 sm:flex-row sm:gap-12">
            <nav aria-label={t('footer.product')} className="flex flex-col gap-2">
              <span className="text-xs font-medium text-muted-foreground">
                {t('footer.product')}
              </span>
              <Link
                to="/"
                className="text-sm text-muted-foreground transition-colors hover:text-foreground"
              >
                {t('nav.markets')}
              </Link>
              <Link
                to="/watchlist"
                className="text-sm text-muted-foreground transition-colors hover:text-foreground"
              >
                {t('nav.watchlist')}
              </Link>
            </nav>

            <div className="flex flex-col gap-2">
              <span className="text-xs font-medium text-muted-foreground">
                {t('common.language')}
              </span>
              <LanguageInlineSwitcher />
            </div>
          </div>
        </div>

        <p className="border-t pt-6 text-xs text-muted-foreground">
          {t('footer.copyright', { year: new Date().getFullYear() })}
        </p>
      </div>
    </footer>
  )
}
