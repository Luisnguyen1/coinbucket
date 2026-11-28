import { useCallback, useSyncExternalStore } from 'react'

const STORAGE_KEY = 'cb:fav-pairs'

/** Module-level cache so every selector instance shares one source of truth. */
let favorites: string[] = readStorage()
const listeners = new Set<() => void>()

function readStorage(): string[] {
  try {
    const raw = localStorage.getItem(STORAGE_KEY)
    const parsed: unknown = raw ? JSON.parse(raw) : []
    return Array.isArray(parsed) ? parsed.filter((v): v is string => typeof v === 'string') : []
  } catch {
    return []
  }
}

function writeStorage(next: string[]) {
  favorites = next
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(next))
  } catch {
    // Private mode / quota — in-memory favorites still work for the session.
  }
  for (const listener of listeners) listener()
}

function subscribe(listener: () => void) {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

/**
 * Favorite trading pairs (client preference, persisted at `cb:fav-pairs`).
 * Starred pairs pin to the top of the pair selector; purely a UI sort — no
 * server semantics.
 */
export function useFavoritePairs() {
  const list = useSyncExternalStore(
    subscribe,
    () => favorites,
    () => favorites as string[],
  )

  const toggleFavorite = useCallback((symbol: string) => {
    writeStorage(
      favorites.includes(symbol) ? favorites.filter((s) => s !== symbol) : [symbol, ...favorites],
    )
  }, [])

  return { favorites: list, toggleFavorite }
}
