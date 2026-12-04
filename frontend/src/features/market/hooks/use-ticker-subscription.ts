import { useEffect } from 'react'

import { useMarketHubApi } from './market-hub-context'

/**
 * Subscribes the calling component to live ticker updates for `slugs` while it is mounted.
 *
 * The effect key is the sorted, de-duplicated slug list as a string, so passing a fresh
 * array every render (`coins.map(...)`) does not resubscribe, and reordering is a no-op.
 * On unmount or when the list changes, the previous registration is released; slugs still
 * used by another component stay subscribed (ref-count in the hub).
 */
export function useTickerSubscription(slugs: readonly string[]): void {
  const hub = useMarketHubApi()
  // Slugs match ^[a-z0-9-]+$ on the server, so a comma is a safe separator.
  const key = [...new Set(slugs)].sort().join(',')

  useEffect(() => {
    if (!hub || key === '') return
    return hub.subscribe(key.split(','))
  }, [hub, key])
}