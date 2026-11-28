/* eslint-disable react-hooks/set-state-in-effect -- The count-up clock is an external animation source: the first frame is committed in a layout effect so the final value never flashes before the animation starts. */
import { useLayoutEffect, useRef, useState } from 'react'

/**
 * Count-up for hero numerals: animates 0 → `target` once, on first paint of the
 * data (≤800ms, ease-out), then snaps on every later update so live refreshes
 * never re-animate. Tabular numerals keep the width stable; reduced-motion
 * users get the value immediately. `useLayoutEffect` makes frame zero read 0 —
 * no full-value flash before the animation starts.
 */
export function useCountUp(target: number | null, durationMs = 700): number | null {
  const [value, setValue] = useState<number | null>(target)
  const animatedRef = useRef(false)

  useLayoutEffect(() => {
    if (target == null) {
      setValue(null)
      return
    }
    // Already animated once (or mid-run): snap to the newest value.
    if (animatedRef.current) {
      setValue(target)
      return
    }
    animatedRef.current = true

    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
      setValue(target)
      return
    }

    const start = performance.now()
    let raf = 0
    const tick = (now: number) => {
      const t = Math.min(1, (now - start) / durationMs)
      const eased = 1 - Math.pow(1 - t, 3)
      setValue(target * eased)
      if (t < 1) raf = requestAnimationFrame(tick)
    }
    raf = requestAnimationFrame(tick)
    return () => cancelAnimationFrame(raf)
  }, [target, durationMs])

  return value
}
