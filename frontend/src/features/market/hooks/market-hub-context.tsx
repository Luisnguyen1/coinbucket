import { createContext, useContext } from 'react'

/**
 * Public surface of the market hub for pages: ref-counted, batched ticker subscriptions.
 * Provided once by the root layout (`routes/__root.tsx`); pages normally go through
 * `useTickerSubscription` instead of calling this directly.
 */
export type MarketHubApi = {
  /**
   * Registers interest in the given coin slugs and returns an idempotent release function.
   * Two callers using the same slug share one server subscription (ref-count).
   */
  subscribe: (slugs: string[]) => () => void
}

export const MarketHubContext = createContext<MarketHubApi | null>(null)

/** Returns the hub API, or `null` outside the provider (e.g. isolated component tests). */
export function useMarketHubApi(): MarketHubApi | null {
  return useContext(MarketHubContext)
}