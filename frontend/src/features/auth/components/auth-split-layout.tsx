import { Link } from '@tanstack/react-router'
import { Coins, Lock, ShieldCheck } from 'lucide-react'
import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'

import { LanguageSwitcher } from '@/components/layout/language-switcher'

/**
 * Auth shell: one centered column. Brand row with the language switch at the top,
 * the form itself, two factual security lines, a quiet footer. No illustration,
 * floating coins or slogan beside the form (PICKS #18) — the only colour is the
 * amber brand mark. Content is visible immediately (no entrance animation).
 */
export function AuthSplitLayout({
  title,
  description,
  children,
}: {
  title: string
  description: string
  children: ReactNode
}) {
  const { t } = useTranslation()

  return (
    <div className="flex min-h-svh flex-col bg-background">
      {/* One column for everything — brand, form, security lines, footer — so every
          left edge lines up on a wide screen instead of a form floating mid-page. */}
      <div className="mx-auto flex w-full max-w-sm flex-1 flex-col px-6 py-6 lg:py-8">
        <div className="flex items-center justify-between gap-4">
          <Link
            to="/"
            className="flex items-center gap-2.5 rounded-md focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
          >
            <span
              aria-hidden
              className="flex size-8 items-center justify-center rounded-lg bg-primary/15 text-primary"
            >
              <Coins className="size-4.5" />
            </span>
            <span className="text-base font-semibold tracking-tight">CoinBucket</span>
          </Link>
          <LanguageSwitcher />
        </div>

        <main className="flex flex-1 flex-col justify-center py-10">
          <h1 className="text-2xl font-semibold tracking-tight text-balance">{title}</h1>
          <p className="mt-1.5 text-sm leading-relaxed text-muted-foreground">{description}</p>
          <div className="mt-7">{children}</div>
        </main>

        <div className="flex flex-col gap-2 border-t pt-5">
          <span className="flex items-start gap-2 text-xs leading-snug text-muted-foreground">
            <Lock aria-hidden className="mt-0.5 size-3.5 shrink-0 text-primary" />
            {t('auth.brand.trustTokens')}
          </span>
          <span className="flex items-start gap-2 text-xs leading-snug text-muted-foreground">
            <ShieldCheck aria-hidden className="mt-0.5 size-3.5 shrink-0 text-primary" />
            {t('auth.brand.trustTwoFactor')}
          </span>
        </div>

        <footer className="mt-6 text-xs text-muted-foreground">{t('auth.brand.footer')}</footer>
      </div>
    </div>
  )
}
