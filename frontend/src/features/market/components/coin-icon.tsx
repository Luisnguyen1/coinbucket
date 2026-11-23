import { useState } from 'react'

import { cn } from '@/lib/utils'

/**
 * Local brand art for well-known coins, bundled at build time from
 * `public/coins/<slug>.svg` (thesvg.org brand marks). Slugs without a local
 * file simply 404 and fall through to the API-provided image, then the
 * monogram — a cheap, cacheable first hop for the coins people see most.
 *
 * Sibling features reuse `coinIconSrc(slug)` to point at the same chain.
 */
export function coinIconSrc(slug: string): string {
  return `/coins/${slug}.svg`
}

type CoinIconProps = {
  /** API-provided image URL (second hop in the fallback chain). */
  src: string | null
  symbol: string
  /** Coin slug — local brand SVGs are tried first when present. */
  slug?: string
  className?: string
}

/** Which hop of the fallback chain failed last; reset when the inputs change. */
type Failures = { key: string; local: boolean; remote: boolean }

/** Shared presentation for every hop: quiet disc + hairline ring, both themes. */
const BASE = cn(
  'size-6 shrink-0 rounded-full bg-muted/60 ring-1 ring-foreground/10',
  'dark:ring-white/12',
)

export function CoinIcon({ src, symbol, slug, className }: CoinIconProps) {
  const localSrc = slug ? coinIconSrc(slug) : null
  const key = `${slug ?? ''}|${src ?? ''}`
  const [failures, setFailures] = useState<Failures>({ key, local: false, remote: false })
  // Adjust-state-during-render: a changed slug/src rewinds the fallback chain.
  if (failures.key !== key) setFailures({ key, local: false, remote: false })

  if (localSrc && !failures.local) {
    return (
      <img
        src={localSrc}
        alt=""
        loading="lazy"
        decoding="async"
        aria-hidden
        draggable={false}
        onError={() => setFailures((f) => ({ ...f, local: true }))}
        className={cn(BASE, className)}
      />
    )
  }

  if (src && !failures.remote) {
    return (
      <img
        src={src}
        alt=""
        loading="lazy"
        decoding="async"
        aria-hidden
        draggable={false}
        onError={() => setFailures((f) => ({ ...f, remote: true }))}
        className={cn(BASE, className)}
      />
    )
  }

  // Brand-neutral monogram disc: soft gradient + inset hairline + faint outer
  // halo so it sits comfortably next to real brand art on both themes.
  return (
    <span
      aria-hidden
      className={cn(
        'inline-flex size-6 shrink-0 items-center justify-center rounded-full text-[9px] font-bold tracking-tight text-foreground/75 ring-1 ring-foreground/15 ring-inset',
        'bg-linear-to-br from-secondary to-muted',
        'shadow-[inset_0_1px_0_0_color-mix(in_oklch,var(--foreground)_14%,transparent)]',
        className,
      )}
    >
      {symbol.slice(0, 2).toUpperCase()}
    </span>
  )
}
