import { useState } from 'react'

import { useFormat } from '@/lib/format'
import { cn } from '@/lib/utils'

type Flash = { direction: 'up' | 'down'; key: number }

/**
 * Live USD price that briefly flashes green/red whenever the value changes (e.g. live ticker).
 * Rendered in the active display currency and locale via `useFormat`.
 */
export function LivePrice({ valueUsd, className }: { valueUsd: number; className?: string }) {
  const { price } = useFormat()
  // "Adjust state during render" pattern: compare with the previous value without effects.
  const [previous, setPrevious] = useState(valueUsd)
  const [flash, setFlash] = useState<Flash | null>(null)

  if (valueUsd !== previous) {
    setPrevious(valueUsd)
    setFlash({ direction: valueUsd > previous ? 'up' : 'down', key: (flash?.key ?? 0) + 1 })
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
      {price(valueUsd)}
    </span>
  )
}
