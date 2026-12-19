import type { AnalysisInterval, AnalysisMethodology } from '../types'

export type AgentInterval = Extract<AnalysisInterval, '1h' | '4h' | '1d'>

/** Coin card the agent attaches to a step or an answer. */
export type AgentCoinCard = {
  slug: string
  symbol: string
  name: string
  imageUrl?: string | null
  price?: number | null
  change24hPct?: number | null
  rank?: number | null
  trendSignal?: string | null
  compositeScore?: number | null
}

export type AgentLink = { label: string; href: string }

/** Server-sent events emitted by POST /api/market/agent/chat (see AgentEvents.cs). */
export type AgentEvent =
  | { type: 'started'; authenticated: boolean; tools: string[] }
  | { type: 'model'; model: string }
  | { type: 'step'; index: number }
  | { type: 'delta'; text: string }
  | { type: 'reasoning'; text: string }
  | { type: 'retry'; reason: string }
  | {
      type: 'tool_start'
      id: string
      name: string
      label: string
      arguments: Record<string, unknown>
    }
  | {
      type: 'tool_end'
      id: string
      name: string
      ok: boolean
      summary: string
      durationMs: number
      coins: AgentCoinCard[]
      link?: AgentLink | null
      mutated?: 'watchlist' | 'alerts' | null
    }
  | {
      type: 'done'
      model: string
      usedFallback: boolean
      coins: AgentCoinCard[]
      links: AgentLink[]
      suggestions: string[]
      generatedAt: string
    }
  | { type: 'error'; message: string }

export type AgentStepStatus = 'running' | 'done' | 'error'

/** One tool invocation as shown in the "work log" of an assistant message. */
export type AgentToolStep = {
  id: string
  name: string
  label: string
  status: AgentStepStatus
  summary?: string
  durationMs?: number
}

/**
 * What the agent did before answering, in order: model reasoning, short narration it wrote before
 * calling tools, and the tool calls themselves. Rendered as one collapsible "thinking" block.
 */
export type AgentActivity =
  | { kind: 'thinking'; id: string; text: string }
  | { kind: 'note'; id: string; text: string }
  | ({ kind: 'tool' } & AgentToolStep)

export type AgentMessage = {
  id: string
  role: 'user' | 'assistant'
  content: string
  createdAt: string
  /** Assistant only. */
  status?: 'streaming' | 'done' | 'error' | 'stopped'
  activity?: AgentActivity[]
  /** Milliseconds the agent worked before the answer started (shown as "Thought for 12s"). */
  workMs?: number
  /** @deprecated Messages saved before `activity` existed; read through `activityOf`. */
  steps?: AgentToolStep[]
  /** @deprecated See `steps`. */
  reasoning?: string
  coins?: AgentCoinCard[]
  links?: AgentLink[]
  suggestions?: string[]
  model?: string
  usedFallback?: boolean
  error?: string
}

export type AgentChatRequest = {
  messages: Array<{ role: 'user' | 'assistant'; content: string }>
  focusSlugs?: string[]
  language: 'vi' | 'en'
  interval: AgentInterval
  methodology: AnalysisMethodology
  model?: string
}

export type AgentConversation = {
  id: string
  title: string
  focusSlugs: string[]
  methodology: AnalysisMethodology
  interval: AgentInterval
  model: string
  messages: AgentMessage[]
  updatedAt: string
}
