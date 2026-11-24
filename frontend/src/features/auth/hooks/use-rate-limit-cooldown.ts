import { useEffect, useState } from 'react'

/**
 * Counts down the seconds the API asked the client to wait after a 429.
 * While it runs, forms disable their submit button and show the remaining time.
 */
export function useRateLimitCooldown() {
  const [seconds, setSeconds] = useState(0)

  useEffect(() => {
    if (seconds <= 0) return

    const timer = window.setInterval(() => setSeconds((value) => Math.max(0, value - 1)), 1000)
    return () => window.clearInterval(timer)
  }, [seconds])

  /** Starts the countdown. Values below one second are treated as one second. */
  const start = (value: number) => setSeconds(Math.max(1, Math.ceil(value)))

  return { seconds, start, isCoolingDown: seconds > 0 }
}
