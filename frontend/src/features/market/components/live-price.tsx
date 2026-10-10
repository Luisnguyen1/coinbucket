import { useState } from 'react'

import { formatUsd } from '@/lib/format'
import { cn } from '@/lib/utils'

type Flash = { direction: 'up' | 'down'; key: number }

/** USD price that briefly flashes green/red whenever the value changes (e.g. live ticker). */
export function LivePrice({ value, className }: { value: number; className?: string }) {
  // "Adjust state during render" pattern: compare with the previous value without effects.
  const [previous, setPrevious] = useState(value)
  const [flash, setFlash] = useState<Flash | null>(null)

  if (value !== previous) {
    setPrevious(value)
    setFlash({ direction: value > previous ? 'up' : 'down', key: (flash?.key ?? 0) + 1 })
  }

  return (
    <span
      // Changing the key remounts the span, restarting the CSS animation.
      key={flash?.key ?? 0}
      className={cn(
        'rounded px-1 tabular-nums',
        flash && (flash.direction === 'up' ? 'flash-up' : 'flash-down'),
        className,
      )}
    >
      {formatUsd(value)}
    </span>
  )
}
