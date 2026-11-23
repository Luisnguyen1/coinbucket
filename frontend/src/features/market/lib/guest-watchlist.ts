import type { QueryClient } from '@tanstack/react-query'
import { useSyncExternalStore } from 'react'
import { toast } from 'sonner'

import type { CoinSummary } from '@/lib/api/types'
import { i18n } from '@/lib/i18n'

import { marketKeys, marketQueries, watchlistApi } from '../api/market-api'

/**
 * Guest watchlist (WCH-002): anonymous users star coins into a localStorage set
 * (cb:guest-watchlist). On login/registration the set is PUT-merged into the
 * server watchlist (dedupe by slug) and cleared. Entries store the coin summary
 * at star time so the watchlist page renders without a round-trip; prices on
 * guest rows are that snapshot.
 */

export const GUEST_WATCHLIST_KEY = 'cb:guest-watchlist'

/**
 * Snapshot of a CoinSummary at star time — kept whole so the guest watchlist
 * renders through the same table component without adapters.
 */
export type GuestWatchEntry = CoinSummary

const listeners = new Set<() => void>()

function notify() {
  listeners.forEach((cb) => cb())
}

/**
 * useSyncExternalStore requires getSnapshot to return a stable reference until
 * the store changes — so the parsed list is memoized against the raw string.
 */
let cache: GuestWatchEntry[] | null = null
let cachedRaw: string | null = null

function parse(raw: string | null): GuestWatchEntry[] {
  if (!raw) return []
  try {
    const parsed: unknown = JSON.parse(raw)
    if (!Array.isArray(parsed)) return []
    return parsed.filter(
      (item): item is GuestWatchEntry =>
        typeof item === 'object' && item !== null && 'slug' in item && 'symbol' in item,
    )
  } catch {
    return []
  }
}

export function readGuestWatchlist(): GuestWatchEntry[] {
  const raw = (() => {
    try {
      return localStorage.getItem(GUEST_WATCHLIST_KEY)
    } catch {
      return null
    }
  })()
  if (cache === null || cachedRaw !== raw) {
    cache = parse(raw)
    cachedRaw = raw
  }
  return cache
}

function write(entries: GuestWatchEntry[]) {
  try {
    const raw = JSON.stringify(entries)
    localStorage.setItem(GUEST_WATCHLIST_KEY, raw)
    cache = entries
    cachedRaw = raw
  } catch {
    // Private mode / quota: guest stars are a nicety, never an error.
  }
  notify()
}

/** Adds the coin if absent, removes it if present; returns the new watched state. */
export function toggleGuestWatch(coin: GuestWatchEntry): boolean {
  const entries = readGuestWatchlist()
  const watched = entries.some((e) => e.slug === coin.slug)
  write(watched ? entries.filter((e) => e.slug !== coin.slug) : [coin, ...entries])
  return !watched
}

export function clearGuestWatchlist() {
  write([])
}

export function subscribeGuestWatchlist(listener: () => void): () => void {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

/** Live guest watchlist entries for components. */
export function useGuestWatchlist(): GuestWatchEntry[] {
  return useSyncExternalStore(subscribeGuestWatchlist, readGuestWatchlist, () => [])
}

/**
 * Merges the guest set into the authenticated watchlist (dedupe by slug: only
 * slugs the server does not have are PUT), clears the local set and toasts.
 * Called from the login success path; on failure the guest set survives and the
 * next login retries the merge — stars are never lost silently.
 */
export async function mergeGuestWatchlist(queryClient: QueryClient): Promise<void> {
  const guest = readGuestWatchlist()
  if (guest.length === 0) return

  try {
    const server = await queryClient.fetchQuery(marketQueries.watchlist())
    const serverSlugs = new Set(server.map((c) => c.slug))
    const missing = guest.filter((g) => !serverSlugs.has(g.slug))
    if (missing.length > 0) {
      await Promise.all(missing.map((g) => watchlistApi.add(g.slug)))
    }
    clearGuestWatchlist()
    await queryClient.invalidateQueries({ queryKey: marketKeys.watchlist() })
    toast.success(i18n.t('watchlist.guestMergedToast'))
  } catch {
    // Keep the guest set; the next login retries the merge.
  }
}
