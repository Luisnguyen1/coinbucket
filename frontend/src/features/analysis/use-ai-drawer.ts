import { create } from 'zustand'

import type { AnalysisMethodology } from './types'

const MAX_FOCUS_COINS = 4

function normalizeSlugs(slugs?: string[]): string[] | null {
  if (!slugs || slugs.length === 0) return null
  const unique = Array.from(
    new Set(slugs.map((s) => s.trim().toLowerCase()).filter(Boolean)),
  ).slice(0, MAX_FOCUS_COINS)
  return unique.length > 0 ? unique : null
}

export type AiDrawerState = {
  isOpen: boolean
  focusSlugs: string[]
  methodology: AnalysisMethodology
  openWith: (slugs?: string[], methodology?: AnalysisMethodology) => void
  setOpen: (open: boolean) => void
  close: () => void
}

/** Global state for the slide-over AI Research Analyst drawer. */
export const useAiDrawer = create<AiDrawerState>((set) => ({
  isOpen: false,
  focusSlugs: ['bitcoin'],
  methodology: 'comprehensive',
  openWith: (slugs, methodology) =>
    set((state) => ({
      isOpen: true,
      focusSlugs: normalizeSlugs(slugs) ?? state.focusSlugs,
      methodology: methodology ?? state.methodology,
    })),
  setOpen: (open) => set({ isOpen: open }),
  close: () => set({ isOpen: false }),
}))
