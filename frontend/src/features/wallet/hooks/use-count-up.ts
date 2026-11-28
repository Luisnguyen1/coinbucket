/* eslint-disable react-hooks/set-state-in-effect -- The count-up clock is an external animation source: each frame drives the displayed value until the target lands. */
import { useEffect, useRef, useState } from 'react'

/**
 * Count-up for hero numerals on first paint only: ≤800ms, ease-out, tabular
 * rendering keeps width stable (no layout shift). Honors prefers-reduced-motion
 * by jumping straight to the target. Later target changes render instantly —
 * the choreography belongs to the load moment, not to live updates.
 */
export function useCountUp(target: number | null, durationMs = 800): number | null {
  const [display, setDisplay] = useState<number | null>(target)
  const animatedRef = useRef(false)

  useEffect(() => {
    if (target == null) return
    if (animatedRef.current) {
      setDisplay(target)
      return
    }
    animatedRef.current = true

    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
      setDisplay(target)
      return
    }

    const start = performance.now()
    let raf = 0
    const tick = (now: number) => {
      const progress = Math.min(1, (now - start) / durationMs)
      const eased = 1 - Math.pow(1 - progress, 3)
      setDisplay(target * eased)
      if (progress < 1) raf = requestAnimationFrame(tick)
      else setDisplay(target)
    }
    raf = requestAnimationFrame(tick)
    return () => cancelAnimationFrame(raf)
  }, [target, durationMs])

  return display
}
