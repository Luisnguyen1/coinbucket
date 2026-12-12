import { Link } from '@tanstack/react-router'
import { Coins } from 'lucide-react'
import type { ReactNode } from 'react'

import { LanguageSwitcher } from '@/components/layout/language-switcher'

/**
 * Auth shell: one centered column. Brand row with the language switch at the top,
 * then the form. No illustration, floating coins, slogan, technical token notes or
 * slogan footer beside the form (PICKS #18, CB-R3 #9) — the only colour is the
 * amber brand mark. Content is visible immediately (no entrance animation).
 */
export function AuthSplitLayout({
  title,
  description,
  children,
}: {
  title: string
  /** Optional supporting line; the H1 alone is enough on most forms. */
  description?: string
  children: ReactNode
}) {
  return (
    <div className="flex min-h-svh flex-col bg-background">
      {/* One column for everything — brand and form — so every left edge lines up
          on a wide screen instead of a form floating mid-page. */}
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
          {description ? (
            <p className="mt-1.5 text-sm leading-relaxed text-muted-foreground">{description}</p>
          ) : null}
          <div className="mt-7">{children}</div>
        </main>
      </div>
    </div>
  )
}
