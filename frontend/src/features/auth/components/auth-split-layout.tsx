import { Link } from '@tanstack/react-router'
import { Coins } from 'lucide-react'
import { useEffect, useState } from 'react'
import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'

import { LanguageSwitcher } from '@/components/layout/language-switcher'
import { useThemeStore } from '@/lib/theme'

/** Matches Tailwind's `lg` breakpoint; the brand panel only exists from here up. */
const WIDE_QUERY = '(min-width: 1024px)'

function useMediaQuery(query: string) {
  const [matches, setMatches] = useState(() =>
    typeof window === 'undefined' ? false : window.matchMedia(query).matches,
  )
  useEffect(() => {
    const media = window.matchMedia(query)
    const onChange = () => setMatches(media.matches)
    onChange()
    media.addEventListener('change', onChange)
    return () => media.removeEventListener('change', onChange)
  }, [query])
  return matches
}

/**
 * Brand panel beside the form on wide screens (CB4-10). The moving background is a
 * self-made canvas loop of candles and a price line (`public/media/auth-bg.*`).
 * Phones never request the video: it only mounts above `lg`, in the dark theme, and
 * with motion allowed. The light theme keeps its own static poster so a dark block
 * never sits in the middle of a light page.
 */
function AuthBrandPanel() {
  const { t } = useTranslation()
  const theme = useThemeStore((s) => s.theme)
  const isWide = useMediaQuery(WIDE_QUERY)
  const reduceMotion = useMediaQuery('(prefers-reduced-motion: reduce)')
  const showVideo = isWide && theme === 'dark' && !reduceMotion
  if (!isWide) return null

  return (
    <div className="relative hidden h-full overflow-hidden rounded-2xl border bg-neutral-950 lg:block">
      {showVideo ? (
        <video
          autoPlay
          muted
          loop
          playsInline
          preload="metadata"
          poster="/media/auth-bg-poster.webp"
          aria-hidden
          className="absolute inset-0 size-full object-cover"
        >
          <source src="/media/auth-bg.webm" type="video/webm" />
          <source src="/media/auth-bg.mp4" type="video/mp4" />
        </video>
      ) : (
        <img
          src={
            theme === 'dark' ? '/media/auth-bg-poster.webp' : '/media/auth-bg-poster-light.webp'
          }
          alt=""
          aria-hidden
          className="absolute inset-0 size-full object-cover"
        />
      )}
      {/* Bottom scrim keeps the sentence readable on top of the moving chart. */}
      <div
        aria-hidden
        className={
          theme === 'dark'
            ? 'absolute inset-0 bg-linear-to-t from-black/75 via-black/25 to-transparent'
            : 'absolute inset-0 bg-linear-to-t from-white/85 via-white/30 to-transparent'
        }
      />
      <div className="relative flex h-full flex-col justify-end p-10">
        <span
          className={
            theme === 'dark'
              ? 'flex size-10 items-center justify-center rounded-xl bg-white/10 text-amber-300'
              : 'flex size-10 items-center justify-center rounded-xl bg-black/5 text-amber-700'
          }
        >
          <Coins className="size-5" aria-hidden />
        </span>
        <p
          className={
            theme === 'dark'
              ? 'mt-4 text-2xl font-semibold tracking-tight text-white'
              : 'mt-4 text-2xl font-semibold tracking-tight text-foreground'
          }
        >
          CoinBucket
        </p>
        <p
          className={
            theme === 'dark'
              ? 'mt-2 max-w-xs text-sm leading-relaxed text-white/80'
              : 'mt-2 max-w-xs text-sm leading-relaxed text-muted-foreground'
          }
        >
          {t('auth.brandPanel.tagline')}
        </p>
      </div>
    </div>
  )
}

/**
 * Auth shell: on phones a single centred column; from `lg` the form sits in the left
 * column and a rounded brand panel fills the right half. Brand row, form and language
 * switch stay exactly as they were — only the panel around them is new (CB4-10).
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
    <div className="grid min-h-svh grid-cols-1 bg-background lg:grid-cols-2">
      <div className="flex min-w-0 flex-col px-6 py-6 lg:px-12 lg:py-8">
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

        <main className="mx-auto flex w-full max-w-sm flex-1 flex-col justify-center py-10">
          <h1 className="text-2xl font-semibold tracking-tight text-balance">{title}</h1>
          {description ? (
            <p className="mt-1.5 text-sm leading-relaxed text-muted-foreground">{description}</p>
          ) : null}
          <div className="mt-7">{children}</div>
        </main>
      </div>

      <div className="hidden p-4 lg:block">
        <AuthBrandPanel />
      </div>
    </div>
  )
}
