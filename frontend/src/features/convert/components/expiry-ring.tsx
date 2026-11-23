import { useTranslation } from 'react-i18next'

import { cn } from '@/lib/utils'

import { elapsedFraction, isExpired, secondsLeft } from '../lib/expiry'

const RADIUS = 15.9155 // circumference ≈ 100 — dash math stays in percents
const CIRCUMFERENCE = 2 * Math.PI * RADIUS

/**
 * 15s expiry countdown: an SVG ring depleting with the quote's validity window
 * plus the remaining seconds. Brand amber while healthy, destructive once the
 * window is nearly gone or expired.
 */
export function ExpiryRing({ expiresAt, now }: { expiresAt: string; now: number }) {
  const { t } = useTranslation()
  const expired = isExpired(expiresAt, now)
  const seconds = secondsLeft(expiresAt, now)
  const fraction = elapsedFraction(expiresAt, now)
  const urgent = expired || seconds <= 5

  return (
    <span
      className="relative inline-flex size-11 shrink-0 items-center justify-center"
      role="timer"
      aria-label={expired ? t('convert.expired') : t('convert.expiresIn', { seconds })}
    >
      <svg viewBox="0 0 36 36" className="absolute size-11 -rotate-90" aria-hidden>
        <circle cx="18" cy="18" r={RADIUS} fill="none" strokeWidth="2.5" className="stroke-muted" />
        <circle
          cx="18"
          cy="18"
          r={RADIUS}
          fill="none"
          strokeWidth="2.5"
          strokeLinecap="round"
          strokeDasharray={CIRCUMFERENCE}
          strokeDashoffset={CIRCUMFERENCE * fraction}
          className={cn(
            'transition-[stroke-dashoffset,stroke] duration-500',
            urgent ? 'stroke-destructive' : 'stroke-primary',
          )}
        />
      </svg>
      <span
        className={cn(
          'text-xs font-medium tabular-nums',
          urgent ? 'text-destructive' : 'text-muted-foreground',
        )}
      >
        {expired ? '—' : seconds}
      </span>
    </span>
  )
}
