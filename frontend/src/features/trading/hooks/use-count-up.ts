/* eslint-disable react-hooks/set-state-in-effect -- The count-up clock is an external animation source: each frame drives the displayed value until the target lands. */
import { useEffect, useRef, useState } from 'react'

const prefersReducedMotion = () =>
  typeof window.matchMedia === 'function' &&
  window.matchMedia('(prefers-reduced-motion: reduce)').matches

/**
 * Count-up for hero numerals on first paint only (DESIGN.md elevation layer:
 * ≤800ms, no layout shift). Animates 0 → `target` once when `target` first
 * becomes finite; later target changes snap instantly (a balance refresh must
 * not re-run a showy animation). Reduced motion renders the final value.
 */
export function useCountUp(target: number | null, durationMs = 700): number | null {
  // First paint shows 0 (not the target) when a count-up is about to run, so the
  // very first frame doesn't flash the final value before the animation lands.
  const [value, setValue] = useState<number | null>(() =>
    target === null || !Number.isFinite(target) || prefersReducedMotion() ? target : 0,
  )
  const animatedRef = useRef(false)
  const frameRef = useRef<number>(0)

  useEffect(() => {
    if (target === null || !Number.isFinite(target)) {
      setValue(target)
      return
    }
    // First finite target runs the count-up; subsequent updates snap.
    if (animatedRef.current || prefersReducedMotion()) {
      animatedRef.current = true
      setValue(target)
      return
    }
    animatedRef.current = true
    const start = performance.now()
    const tick = (now: number) => {
      const progress = Math.min((now - start) / durationMs, 1)
      // easeOutCubic — fast start, gentle landing.
      const eased = 1 - (1 - progress) ** 3
      setValue(target * eased)
      if (progress < 1) frameRef.current = requestAnimationFrame(tick)
    }
    frameRef.current = requestAnimationFrame(tick)
    return () => cancelAnimationFrame(frameRef.current)
  }, [target, durationMs])

  return value
}
