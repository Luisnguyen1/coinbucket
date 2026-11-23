import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import { useAuth } from '@/features/auth/hooks/use-auth'
import type { CoinSummary } from '@/lib/api/types'

import { marketKeys, marketQueries, watchlistApi } from '../api/market-api'
import { useGuestWatchlist } from '../lib/guest-watchlist'

// Cross-feature surface: the auth feature calls this after login (WCH-002 guest merge).
export { mergeGuestWatchlist } from '../lib/guest-watchlist'

export function useWatchlist() {
  const { isAuthenticated } = useAuth()
  return useQuery({ ...marketQueries.watchlist(), enabled: isAuthenticated })
}

/** Set of watched slugs for quick "is starred" lookups in tables. */
export function useWatchedSlugs(): Set<string> {
  const { data } = useWatchlist()
  return new Set(data?.map((c) => c.slug))
}

/**
 * Slugs watched by the current visitor: the server watchlist when signed in,
 * the localStorage guest set otherwise (WCH-002). Drives the star column for
 * both audiences on the markets table.
 */
export function useVisitorWatchedSlugs(): Set<string> {
  const { isAuthenticated } = useAuth()
  const server = useWatchedSlugs()
  const guest = useGuestWatchlist()
  if (isAuthenticated) return server
  return new Set(guest.map((entry) => entry.slug))
}

/** Optimistically adds/removes a coin, rolling back if the API call fails. */
export function useToggleWatchlist() {
  const queryClient = useQueryClient()
  const key = marketKeys.watchlist()

  return useMutation({
    mutationFn: ({ coin, watched }: { coin: CoinSummary; watched: boolean }) =>
      watched ? watchlistApi.remove(coin.slug) : watchlistApi.add(coin.slug),
    onMutate: async ({ coin, watched }) => {
      await queryClient.cancelQueries({ queryKey: key })
      const previous = queryClient.getQueryData<CoinSummary[]>(key)
      queryClient.setQueryData<CoinSummary[]>(key, (list = []) =>
        watched ? list.filter((c) => c.slug !== coin.slug) : [...list, coin],
      )
      return { previous }
    },
    onError: (_error, _vars, context) => {
      queryClient.setQueryData(key, context?.previous)
    },
    onSettled: () => queryClient.invalidateQueries({ queryKey: key }),
  })
}
