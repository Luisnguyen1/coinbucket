import { create } from 'zustand'

import { useAgentStore } from './agent/agent-store'
import type { AnalysisMethodology } from './types'

export type AiDrawerState = {
  isOpen: boolean
  /** Opens the copilot drawer, pinning these coins (starts a fresh chat if the current one is about others). */
  openWith: (slugs?: string[], methodology?: AnalysisMethodology) => void
  setOpen: (open: boolean) => void
  close: () => void
}

/**
 * Global state for the slide-over AI copilot drawer. The conversation itself lives in the agent store, so the
 * drawer and the full /analyst page share it seamlessly.
 */
export const useAiDrawer = create<AiDrawerState>((set) => ({
  isOpen: false,
  openWith: (slugs, methodology) => {
    useAgentStore.getState().focusOn(slugs, methodology)
    set({ isOpen: true })
  },
  setOpen: (open) => set({ isOpen: open }),
  close: () => set({ isOpen: false }),
}))
