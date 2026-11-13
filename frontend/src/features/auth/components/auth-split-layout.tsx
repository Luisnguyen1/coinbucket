import { Link } from '@tanstack/react-router'
import { Coins, Lock, ShieldCheck } from 'lucide-react'
import { motion, useReducedMotion, type Variants } from 'motion/react'
import type { ReactNode } from 'react'
import { useTranslation } from 'react-i18next'

/**
 * Auth split screen (Persuade mode): form on the left, brand panel on the right.
 * The brand panel is the page's single continuous element (slow coin float) and
 * carries exactly one entrance choreography, both disabled under reduced motion.
 */

const stack: Variants = {
  hidden: {},
  show: { transition: { staggerChildren: 0.07 } },
}

const item: Variants = {
  hidden: { opacity: 0, y: 10 },
  show: { opacity: 1, y: 0, transition: { duration: 0.3, ease: 'easeOut' } },
}

/** Floating coin glyph: one real brand asset drifting within the glow field. */
function FloatingCoin({
  src,
  className,
  duration,
  drift,
}: {
  src: string
  className?: string
  duration: number
  drift: number
}) {
  const reduce = useReducedMotion()
  return (
    <motion.img
      src={src}
      alt=""
      loading="eager"
      aria-hidden
      className={className}
      animate={reduce ? undefined : { y: [-drift, drift] }}
      transition={
        reduce
          ? undefined
          : { duration, repeat: Infinity, repeatType: 'mirror', ease: 'easeInOut' }
      }
    />
  )
}

/** The right half: deep background wash, one amber glow, real coin art, real copy. */
function BrandPanel() {
  const { t } = useTranslation()
  const reduce = useReducedMotion()

  return (
    <motion.aside
      aria-hidden={false}
      className="relative hidden w-[44%] shrink-0 overflow-hidden border-l lg:flex xl:w-[48%]"
      initial={reduce ? undefined : { opacity: 0 }}
      animate={reduce ? undefined : { opacity: 1 }}
      transition={reduce ? undefined : { duration: 0.35, ease: 'easeOut' }}
    >
      {/* Deep wash: card tone fading into the page background. */}
      <div
        aria-hidden
        className="absolute inset-0 bg-[linear-gradient(168deg,var(--card)_0%,var(--background)_72%)]"
      />
      {/* The page's single ambient brand glow (4–8% primary). */}
      <div
        aria-hidden
        className="absolute inset-0 bg-[radial-gradient(58%_46%_at_62%_26%,color-mix(in_oklab,var(--primary)_7%,transparent)_0%,transparent_72%)]"
      />

      <div className="relative flex w-full flex-col justify-between p-10 xl:p-14">
        {/* Coin composition — three real brand glyphs, slow drift. */}
        <div className="relative flex flex-1 items-center justify-center py-10">
          <FloatingCoin
            src="/coins/bitcoin.svg"
            duration={6.5}
            drift={9}
            className="size-24 opacity-90 drop-shadow-[0_18px_36px_oklch(0_0_0/0.35)] xl:size-28"
          />
          <FloatingCoin
            src="/coins/ethereum.svg"
            duration={7.5}
            drift={12}
            className="absolute bottom-[24%] left-[18%] size-16 opacity-80 drop-shadow-[0_14px_28px_oklch(0_0_0/0.3)] xl:size-20"
          />
          <FloatingCoin
            src="/coins/solana.svg"
            duration={8.5}
            drift={7}
            className="absolute top-[28%] right-[16%] size-12 opacity-70 xl:size-14"
          />
        </div>

        {/* One real product fact — no invented claims. */}
        <p className="max-w-sm text-balance text-lg leading-snug font-medium xl:text-xl">
          {t('auth.brand.fact')}
        </p>

        {/* Factual trust microcopy (token handling matches the app's real auth design). */}
        <div className="mt-8 flex flex-col gap-2 border-t pt-5">
          <span className="flex items-center gap-2 text-xs text-muted-foreground">
            <Lock aria-hidden className="size-3.5 shrink-0 text-primary" />
            {t('auth.brand.trustTokens')}
          </span>
          <span className="flex items-center gap-2 text-xs text-muted-foreground">
            <ShieldCheck aria-hidden className="size-3.5 shrink-0 text-primary" />
            {t('auth.brand.trustTwoFactor')}
          </span>
        </div>
      </div>
    </motion.aside>
  )
}

/**
 * Full-viewport auth page: brand row, benefit heading, the form (children),
 * quiet footer — and the brand panel on wide screens.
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
  const reduce = useReducedMotion()

  return (
    <div className="flex min-h-svh bg-background">
      <motion.div
        className="flex min-w-0 flex-1 flex-col px-6 py-6 sm:px-10 lg:py-8"
        {...(reduce ? {} : { variants: stack, initial: 'hidden', animate: 'show' })}
      >
        <motion.div variants={item} className="flex items-center">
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
        </motion.div>

        <main className="mx-auto flex w-full max-w-sm flex-1 flex-col justify-center py-10">
          <motion.div variants={item}>
            <h1 className="text-2xl font-semibold tracking-tight text-balance">{title}</h1>
            <p className="mt-1.5 text-sm leading-relaxed text-muted-foreground">{description}</p>
          </motion.div>
          <motion.div variants={item} className="mt-8">
            {children}
          </motion.div>
        </main>

        <motion.footer variants={item} className="text-xs text-muted-foreground">
          {t('auth.brand.footer')}
        </motion.footer>
      </motion.div>

      <BrandPanel />
    </div>
  )
}
