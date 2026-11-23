import { useState } from 'react'

import { cn } from '@/lib/utils'

type Flash = { direction: 'up' | 'down'; key: number }

/**
 * A live decimal string that flashes green/red on change (pair-quoted — no
 * currency conversion, unlike the market feature's LivePrice).
 */
export function PriceFlash({
  value,
  format,
  className,
}: {
  value: string | null | undefined
  /** Pure formatting fn so callers bind decimals/locale without re-render churn. */
  format: (value: string | null | undefined) => string
  className?: string
}) {
  const [previous, setPrevious] = useState(value)
  const [flash, setFlash] = useState<Flash | null>(null)

  if (value !== previous) {
    const a = Number(previous)
    const b = Number(value)
    setPrevious(value)
    if (Number.isFinite(a) && Number.isFinite(b) && a !== b) {
      setFlash({ direction: b > a ? 'up' : 'down', key: (flash?.key ?? 0) + 1 })
    }
  }

  return (
    <span
      key={flash?.key ?? 0}
      className={cn(
        'tabular-nums',
        flash && (flash.direction === 'up' ? 'flash-up' : 'flash-down'),
        className,
      )}
    >
      {format(value)}
    </span>
  )
}
