import { create } from 'zustand'
import { createJSONStorage, persist, type StateStorage } from 'zustand/middleware'

import { useAuthStore } from '@/features/auth/store'
import { ApiError } from '@/lib/api/client'

import type { AnalysisMethodology } from '../types'
import { applyAgentEvent, newCursor } from './agent-reducer'
import { streamAgentChat } from './agent-stream'
import type { AgentConversation, AgentInterval, AgentMessage } from './agent-types'

const STORAGE_KEY = 'cb:agent-conversations'
const MAX_CONVERSATIONS = 30
const MAX_MESSAGES_PER_CONVERSATION = 60
const MAX_HISTORY_SENT = 20
const MAX_FOCUS = 4

export type SendContext = {
  language: 'vi' | 'en'
  /** Called when a tool changed user data, so the caller can refresh cached queries. */
  onMutated?: (kind: 'watchlist' | 'alerts') => void
  /** Localized error text for non-API failures. */
  messages: { network: string; rateLimited: string }
}

type AgentState = {
  conversations: AgentConversation[]
  activeId: string | null
  /** Conversation currently streaming (not persisted). */
  runningId: string | null

  getActive: () => AgentConversation
  newConversation: (init?: Partial<Pick<AgentConversation, 'focusSlugs' | 'methodology'>>) => string
  setActive: (id: string) => void
  removeConversation: (id: string) => void
  clearAll: () => void
  patchConversation: (
    id: string,
    patch: Partial<Pick<AgentConversation, 'focusSlugs' | 'methodology' | 'interval' | 'model'>>,
  ) => void
  /** Pins coins for the drawer/page; starts a new conversation if the current one is about other coins. */
  focusOn: (slugs?: string[], methodology?: AnalysisMethodology) => void
  send: (id: string, text: string, ctx: SendContext) => Promise<void>
  regenerate: (id: string, ctx: SendContext) => Promise<void>
  stop: () => void
}

export const uid = () =>
  typeof crypto !== 'undefined' && 'randomUUID' in crypto
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random().toString(36).slice(2, 10)}`

const nowIso = () => new Date().toISOString()

function normalizeSlugs(slugs?: string[]): string[] {
  return Array.from(
    new Set((slugs ?? []).map((s) => s.trim().toLowerCase()).filter(Boolean)),
  ).slice(0, MAX_FOCUS)
}

function makeConversation(
  init?: Partial<Pick<AgentConversation, 'focusSlugs' | 'methodology'>>,
): AgentConversation {
  return {
    id: uid(),
    title: '',
    focusSlugs: normalizeSlugs(init?.focusSlugs),
    methodology: init?.methodology ?? 'comprehensive',
    interval: '1h' satisfies AgentInterval,
    model: '',
    messages: [],
    updatedAt: nowIso(),
  }
}

/** localStorage writes are throttled: deltas stream in dozens of times per second. */
function throttledLocalStorage(delayMs = 600): StateStorage {
  let timer: ReturnType<typeof setTimeout> | null = null
  let pending: { name: string; value: string } | null = null
  const flush = () => {
    if (pending) {
      try {
        localStorage.setItem(pending.name, pending.value)
      } catch {
        // Quota exceeded: keep the session in memory only.
      }
    }
    pending = null
    timer = null
  }
  if (typeof window !== 'undefined') window.addEventListener('beforeunload', flush)
  return {
    getItem: (name) => localStorage.getItem(name),
    setItem: (name, value) => {
      pending = { name, value }
      timer ??= setTimeout(flush, delayMs)
    },
    removeItem: (name) => localStorage.removeItem(name),
  }
}

let controller: AbortController | null = null

export const useAgentStore = create<AgentState>()(
  persist(
    (set, get) => {
      const updateConversation = (
        id: string,
        updater: (c: AgentConversation) => AgentConversation,
      ) =>
        set((state) => ({
          conversations: state.conversations.map((c) => (c.id === id ? updater(c) : c)),
        }))

      const updateMessage = (
        conversationId: string,
        messageId: string,
        updater: (m: AgentMessage) => AgentMessage,
      ) =>
        updateConversation(conversationId, (c) => ({
          ...c,
          messages: c.messages.map((m) => (m.id === messageId ? updater(m) : m)),
        }))

      const run = async (conversationId: string, ctx: SendContext) => {
        const conversation = get().conversations.find((c) => c.id === conversationId)
        if (!conversation) return

        const history = conversation.messages
          .filter((m) => m.content.trim() && (m.role === 'user' || m.status !== 'error'))
          .slice(-MAX_HISTORY_SENT)
          .map((m) => ({ role: m.role, content: m.content.slice(0, 20_000) }))
        while (history.length > 0 && history[0]?.role !== 'user') history.shift()
        if (history.at(-1)?.role !== 'user') return

        const assistant: AgentMessage = {
          id: uid(),
          role: 'assistant',
          content: '',
          createdAt: nowIso(),
          status: 'streaming',
          activity: [],
        }
        updateConversation(conversationId, (c) => ({
          ...c,
          messages: [...c.messages, assistant].slice(-MAX_MESSAGES_PER_CONVERSATION),
          updatedAt: nowIso(),
        }))

        controller?.abort()
        const abort = new AbortController()
        controller = abort
        set({ runningId: conversationId })

        // Batch streamed events into one store update per frame.
        const cursor = newCursor()
        let draft = assistant
        let scheduled = false
        const flush = () => {
          scheduled = false
          const snapshot = draft
          updateMessage(conversationId, assistant.id, () => snapshot)
        }
        const schedule = () => {
          if (scheduled) return
          scheduled = true
          if (typeof requestAnimationFrame === 'function') requestAnimationFrame(flush)
          else setTimeout(flush, 16)
        }

        try {
          await streamAgentChat(
            {
              messages: history,
              focusSlugs: conversation.focusSlugs.length > 0 ? conversation.focusSlugs : undefined,
              language: ctx.language,
              interval: conversation.interval,
              methodology: conversation.methodology,
              model: conversation.model || undefined,
            },
            (event) => {
              draft = applyAgentEvent(draft, event, cursor)
              if (event.type === 'tool_end' && event.mutated) ctx.onMutated?.(event.mutated)
              schedule()
            },
            abort.signal,
          )
          if (draft.status === 'streaming') {
            draft = draft.content.trim()
              ? { ...draft, status: 'done' }
              : { ...draft, status: 'error', error: ctx.messages.network }
          }
        } catch (error) {
          if (abort.signal.aborted) {
            draft = { ...draft, status: 'stopped' }
          } else if (error instanceof ApiError) {
            draft = {
              ...draft,
              status: 'error',
              error: error.status === 429 ? ctx.messages.rateLimited : error.message,
            }
          } else {
            draft = { ...draft, status: 'error', error: ctx.messages.network }
          }
        } finally {
          flush()
          if (controller === abort) controller = null
          if (get().runningId === conversationId) set({ runningId: null })
          updateConversation(conversationId, (c) => ({ ...c, updatedAt: nowIso() }))
        }
      }

      return {
        conversations: [],
        activeId: null,
        runningId: null,

        getActive: () => {
          const state = get()
          const active = state.conversations.find((c) => c.id === state.activeId)
          if (active) return active
          const fresh = makeConversation()
          set({ conversations: [fresh, ...state.conversations], activeId: fresh.id })
          return fresh
        },

        newConversation: (init) => {
          const state = get()
          const current = state.conversations.find((c) => c.id === state.activeId)
          // Reuse an untouched conversation instead of stacking empty ones.
          if (current && current.messages.length === 0) {
            updateConversation(current.id, (c) => ({
              ...c,
              focusSlugs: init?.focusSlugs ? normalizeSlugs(init.focusSlugs) : c.focusSlugs,
              methodology: init?.methodology ?? c.methodology,
            }))
            return current.id
          }
          const fresh = makeConversation(init ?? { focusSlugs: current?.focusSlugs })
          set({
            conversations: [fresh, ...state.conversations].slice(0, MAX_CONVERSATIONS),
            activeId: fresh.id,
          })
          return fresh.id
        },

        setActive: (id) => set({ activeId: id }),

        removeConversation: (id) => {
          if (get().runningId === id) get().stop()
          set((state) => {
            const remaining = state.conversations.filter((c) => c.id !== id)
            return {
              conversations: remaining,
              activeId: state.activeId === id ? (remaining[0]?.id ?? null) : state.activeId,
            }
          })
        },

        clearAll: () => {
          get().stop()
          set({ conversations: [], activeId: null })
        },

        patchConversation: (id, patch) =>
          updateConversation(id, (c) => ({
            ...c,
            ...patch,
            ...(patch.focusSlugs ? { focusSlugs: normalizeSlugs(patch.focusSlugs) } : {}),
          })),

        focusOn: (slugs, methodology) => {
          const wanted = normalizeSlugs(slugs)
          const active = get().getActive()
          const sameFocus = wanted.length === 0 || wanted.join(',') === active.focusSlugs.join(',')
          if (active.messages.length === 0 || sameFocus) {
            get().patchConversation(active.id, {
              ...(wanted.length > 0 ? { focusSlugs: wanted } : {}),
              ...(methodology ? { methodology } : {}),
            })
            return
          }
          get().newConversation({
            focusSlugs: wanted,
            methodology: methodology ?? active.methodology,
          })
        },

        send: async (id, text, ctx) => {
          const content = text.trim()
          if (!content || get().runningId) return
          updateConversation(id, (c) => ({
            ...c,
            title: c.title || content.slice(0, 64),
            messages: [
              ...c.messages,
              { id: uid(), role: 'user' as const, content, createdAt: nowIso() },
            ].slice(-MAX_MESSAGES_PER_CONVERSATION),
            updatedAt: nowIso(),
          }))
          set((state) => ({
            // Most recent conversation first.
            conversations: [
              ...state.conversations.filter((c) => c.id === id),
              ...state.conversations.filter((c) => c.id !== id),
            ],
          }))
          await run(id, ctx)
        },

        regenerate: async (id, ctx) => {
          if (get().runningId) return
          updateConversation(id, (c) => {
            const lastUser = c.messages.findLastIndex((m) => m.role === 'user')
            return lastUser < 0 ? c : { ...c, messages: c.messages.slice(0, lastUser + 1) }
          })
          await run(id, ctx)
        },

        stop: () => {
          controller?.abort()
        },
      }
    },
    {
      name: STORAGE_KEY,
      version: 1,
      storage: createJSONStorage(() => throttledLocalStorage()),
      partialize: (state) => ({ conversations: state.conversations, activeId: state.activeId }),
      // A reload mid-stream leaves a dangling "streaming" message: mark it stopped.
      merge: (persisted, current) => {
        const saved = (persisted ?? {}) as Partial<Pick<AgentState, 'conversations' | 'activeId'>>
        const conversations = (saved.conversations ?? []).map((c) => ({
          ...c,
          messages: c.messages.map((m) =>
            m.status === 'streaming' ? { ...m, status: 'stopped' as const } : m,
          ),
        }))
        return { ...current, conversations, activeId: saved.activeId ?? null }
      },
    },
  ),
)

/** The conversation shown in the analyst page and the drawer (created on demand). */
export function useActiveConversation(): AgentConversation | undefined {
  return useAgentStore((s) => s.conversations.find((c) => c.id === s.activeId))
}

// Conversations can contain watchlist and alert details: drop them when the user signs out or switches account.
useAuthStore.subscribe((next, prev) => {
  const signedOut = prev.status === 'authenticated' && next.status === 'anonymous'
  const switched = Boolean(prev.user && next.user && prev.user.id !== next.user.id)
  if (signedOut || switched) useAgentStore.getState().clearAll()
})
