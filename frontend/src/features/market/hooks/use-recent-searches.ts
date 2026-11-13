import { useSyncExternalStore } from 'react'

import type { CoinSummary } from '@/lib/api/types'

/** localStorage key for the omnibox's recent coin searches. */
export const RECENT_SEARCHES_KEY = 'cb:recent-searches'
const MAX_RECENT = 5

export type RecentSearch = Pick<CoinSummary, 'slug' | 'name' | 'symbol'>

/**
 * Recent-search stack for the ⌘K palette (LST-005): a localStorage-backed list of
 * the last 5 coins opened from the palette. Subscribe via useRecentSearches();
 * mutate via rememberRecentSearch/clearRecentSearches.
 */
const listeners = new Set<() => void>()

/**
 * useSyncExternalStore requires getSnapshot to return a stable reference until
 * the store changes — so the parsed list is memoized against the raw string.
 */
let cache: RecentSearch[] | null = null
let cachedRaw: string | null = null

function parse(raw: string | null): RecentSearch[] {
  if (!raw) return []
  try {
    const parsed: unknown = JSON.parse(raw)
    if (!Array.isArray(parsed)) return []
    return parsed.filter(
      (item): item is RecentSearch =>
        typeof item === 'object' &&
        item !== null &&
        'slug' in item &&
        'name' in item &&
        'symbol' in item,
    )
  } catch {
    return []
  }
}

function read(): RecentSearch[] {
  const raw = (() => {
    try {
      return localStorage.getItem(RECENT_SEARCHES_KEY)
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

function write(entries: RecentSearch[]) {
  const next = entries.slice(0, MAX_RECENT)
  try {
    const raw = JSON.stringify(next)
    localStorage.setItem(RECENT_SEARCHES_KEY, raw)
    cache = next
    cachedRaw = raw
  } catch {
    // Private mode / quota: recents are a nicety, never an error.
  }
  listeners.forEach((notify) => notify())
}

/** Most-recent-first, max 5. */
export function useRecentSearches(): RecentSearch[] {
  return useSyncExternalStore(
    (notify) => {
      listeners.add(notify)
      return () => listeners.delete(notify)
    },
    read,
    () => [],
  )
}

/** Pushes an entry to the front, deduped by slug, capped at 5. */
export function rememberRecentSearch(entry: RecentSearch) {
  write([entry, ...read().filter((r) => r.slug !== entry.slug)])
}

export function clearRecentSearches() {
  write([])
}
