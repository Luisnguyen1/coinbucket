import type { AgentCoinCard, AgentEvent, AgentLink, AgentMessage } from './agent-types'

/** Bookkeeping that lives only while a message streams (not persisted). */
export type StreamCursor = {
  /** Length of `content` when the current agent step started; `retry` rolls back to it. */
  stepStart: number
  /** A new step began after some text: the next delta starts a new paragraph. */
  needsBreak: boolean
}

export const newCursor = (): StreamCursor => ({ stepStart: 0, needsBreak: false })

function mergeCoins(
  existing: AgentCoinCard[] | undefined,
  incoming: AgentCoinCard[],
): AgentCoinCard[] {
  const bySlug = new Map((existing ?? []).map((c) => [c.slug, c]))
  for (const coin of incoming) bySlug.set(coin.slug, { ...bySlug.get(coin.slug), ...coin })
  return [...bySlug.values()]
}

function mergeLinks(existing: AgentLink[] | undefined, incoming: AgentLink[]): AgentLink[] {
  const byHref = new Map((existing ?? []).map((l) => [l.href, l]))
  for (const link of incoming) byHref.set(link.href, link)
  return [...byHref.values()].slice(-4)
}

/**
 * Pure reducer: folds one server event into the streaming assistant message.
 * Kept free of React/store code so it is easy to unit-test.
 */
export function applyAgentEvent(
  message: AgentMessage,
  event: AgentEvent,
  cursor: StreamCursor,
): AgentMessage {
  switch (event.type) {
    case 'started':
      return message
    case 'model':
      return { ...message, model: event.model }
    case 'step':
      cursor.stepStart = message.content.length
      cursor.needsBreak = message.content.trim().length > 0
      return message
    case 'delta': {
      let content = message.content
      if (cursor.needsBreak) {
        content = `${content.trimEnd()}\n\n`
        cursor.needsBreak = false
      }
      return { ...message, content: content + event.text }
    }
    case 'reasoning':
      return { ...message, reasoning: (message.reasoning ?? '') + event.text }
    case 'retry': {
      // Drop the failed model's partial step; the next delta restarts the paragraph.
      const content = message.content.slice(0, cursor.stepStart)
      cursor.needsBreak = content.trim().length > 0
      return { ...message, content, reasoning: undefined }
    }
    case 'tool_start':
      return {
        ...message,
        steps: [
          ...(message.steps ?? []),
          { id: event.id, name: event.name, label: event.label, status: 'running' },
        ],
      }
    case 'tool_end':
      return {
        ...message,
        steps: (message.steps ?? []).map((s) =>
          s.id === event.id
            ? {
                ...s,
                status: event.ok ? 'done' : 'error',
                summary: event.summary,
                durationMs: event.durationMs,
              }
            : s,
        ),
        coins: mergeCoins(message.coins, event.coins ?? []),
        links: event.link ? mergeLinks(message.links, [event.link]) : message.links,
      }
    case 'done':
      return {
        ...message,
        status: 'done',
        model: event.model,
        usedFallback: event.usedFallback,
        coins: mergeCoins(message.coins, event.coins ?? []),
        links: mergeLinks(message.links, event.links ?? []),
        suggestions: event.suggestions,
        content: message.content.trim(),
      }
    case 'error':
      return { ...message, status: 'error', error: event.message }
  }
}
