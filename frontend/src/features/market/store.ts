import { create } from 'zustand'

import type { HubStatus } from './hooks/use-market-hub'

type MarketFeedState = {
  /** Connection state of the single market hub opened by the root layout. */
  hubStatus: HubStatus
  /** Epoch ms of the newest ticker timestamp received over the hub; null until the first tick. */
  lastTickAt: number | null
  setHubStatus: (status: HubStatus) => void
  /** Records a tick; older timestamps never move `lastTickAt` backwards. */
  markTick: (timestamp: number) => void
}

export const useMarketFeedStore = create<MarketFeedState>((set) => ({
  hubStatus: 'connecting',
  lastTickAt: null,
  setHubStatus: (hubStatus) => set({ hubStatus }),
  markTick: (timestamp) =>
    set((state) =>
      state.lastTickAt === null || timestamp > state.lastTickAt ? { lastTickAt: timestamp } : state,
    ),
}))