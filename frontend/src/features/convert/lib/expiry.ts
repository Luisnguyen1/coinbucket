import { useEffect, useState } from 'react'

/** Remaining whole seconds before the quote expires, floored at 0. Pure. */
export function secondsLeft(expiresAt: string, now: number = Date.now()): number {
  const remaining = Math.ceil((new Date(expiresAt).getTime() - now) / 1000)
  return Number.isFinite(remaining) ? Math.max(0, remaining) : 0
}

/** True once the expiry moment has passed (0 seconds left == expired). Pure. */
export function isExpired(expiresAt: string, now: number = Date.now()): boolean {
  return secondsLeft(expiresAt, now) <= 0
}

/**
 * Fraction of the validity window already spent, 0..1 (drives the countdown ring).
 * `issuedAt` defaults to "15s before expiry" — the backend's default window — when
 * the caller has no better anchor.
 */
export function elapsedFraction(
  expiresAt: string,
  now: number = Date.now(),
  issuedAt?: string,
): number {
  const end = new Date(expiresAt).getTime()
  const start = issuedAt ? new Date(issuedAt).getTime() : end - 15_000
  if (!Number.isFinite(end) || !Number.isFinite(start) || end <= start) return 1
  return Math.min(1, Math.max(0, (now - start) / (end - start)))
}

/** Ticks every interval so consumers re-render while a quote counts down. */
export function useNow(active: boolean, intervalMs = 500): number {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    if (!active) return
    const id = setInterval(() => setNow(Date.now()), intervalMs)
    return () => clearInterval(id)
  }, [active, intervalMs])
  return now
}
