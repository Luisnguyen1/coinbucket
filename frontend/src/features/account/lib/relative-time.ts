import { useEffect, useState } from 'react'
import type { TFunction } from 'i18next'

/**
 * Relative timestamps for notification feeds ("3 min ago" / "3 phút trước").
 * Falls back to an empty string past 30 days — the caller then renders the
 * absolute date instead. Now ticks every 30s only while a feed is mounted,
 * so rendered ages stay honest without a per-second timer.
 */
export function useNowTicker(active: boolean, intervalMs = 30_000): number {
  const [now, setNow] = useState(() => Date.now())
  useEffect(() => {
    if (!active) return
    const timer = window.setInterval(() => setNow(Date.now()), intervalMs)
    return () => window.clearInterval(timer)
  }, [active, intervalMs])
  return now
}

export function formatRelative(
  value: string | null | undefined,
  now: number,
  t: TFunction,
): string {
  if (!value) return ''
  const time = new Date(value).getTime()
  if (Number.isNaN(time)) return ''
  const diff = Math.max(0, now - time)
  const minutes = Math.floor(diff / 60_000)
  if (minutes < 1) return t('account.notifications.justNow')
  if (minutes < 60) return t('account.notifications.minutesAgo', { count: minutes })
  const hours = Math.floor(minutes / 60)
  if (hours < 24) return t('account.notifications.hoursAgo', { count: hours })
  const days = Math.floor(hours / 24)
  if (days < 30) return t('account.notifications.daysAgo', { count: days })
  return ''
}
