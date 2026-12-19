import type {
  AgentActivity,
  AgentCoinCard,
  AgentEvent,
  AgentLink,
  AgentMessage,
} from './agent-types'

/** Bookkeeping that lives only while a message streams (not persisted). */
export type StreamCursor = {
  /** Length of `content` when the current agent step started; `retry` rolls back to it. */
  stepStart: number
  /** Length of `activity` when the current step started; `retry` drops what the step added. */
  activityStart: number
  /** A new step began after some text: the next delta starts a new paragraph. */
  needsBreak: boolean
  /** Monotonic id source for activity items. */
  seq: number
}

export const newCursor = (): StreamCursor => ({
  stepStart: 0,
  activityStart: 0,
  needsBreak: false,
  seq: 0,
})

// Belt and braces: the server filters tool-call markup, but never show it if a model slips some through.
const TOOL_MARKUP =
  /<\/?(?:tool_call|tool_code|tool_use|function(?:_call)?|invoke|parameter|arg_key|arg_value)\b[\s\S]*$|<function=[\s\S]*$|<\|[\s\S]*$|\[TOOL_CALLS\][\s\S]*$/i

export function stripToolMarkup(text: string): string {
  return text.replace(TOOL_MARKUP, '').trimEnd()
}

/** Old saved messages kept reasoning and tool steps apart; present them as one timeline. */
export function activityOf(message: AgentMessage): AgentActivity[] {
  if (message.activity) return message.activity
  const legacy: AgentActivity[] = []
  if (message.reasoning) legacy.push({ kind: 'thinking', id: 'legacy-r', text: message.reasoning })
  for (const step of message.steps ?? []) legacy.push({ kind: 'tool', ...step })
  return legacy
}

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

const elapsedSince = (createdAt: string, now: number) =>
  Math.max(0, now - new Date(createdAt).getTime())

/**
 * Pure reducer: folds one server event into the streaming assistant message.
 * Kept free of React/store code so it is easy to unit-test; `now` is injectable for the same reason.
 */
export function applyAgentEvent(
  message: AgentMessage,
  event: AgentEvent,
  cursor: StreamCursor,
  now: number = Date.now(),
): AgentMessage {
  const activity = message.activity ?? []
  switch (event.type) {
    case 'started':
      return message
    case 'model':
      return { ...message, model: event.model }
    case 'step':
      cursor.stepStart = message.content.length
      cursor.activityStart = activity.length
      cursor.needsBreak = message.content.trim().length > 0
      return message
    case 'delta': {
      let content = message.content
      if (cursor.needsBreak) {
        content = `${content.trimEnd()}\n\n`
        cursor.needsBreak = false
      }
      return {
        ...message,
        content: content + event.text,
        // The answer starts streaming: the "thinking" phase ends here.
        workMs: message.workMs ?? elapsedSince(message.createdAt, now),
      }
    }
    case 'reasoning': {
      const last = activity.at(-1)
      if (last?.kind === 'thinking' && activity.length > cursor.activityStart) {
        return {
          ...message,
          activity: [...activity.slice(0, -1), { ...last, text: last.text + event.text }],
        }
      }
      return {
        ...message,
        activity: [...activity, { kind: 'thinking', id: `t${cursor.seq++}`, text: event.text }],
      }
    }
    case 'retry': {
      // Drop the failed attempt's partial step; the next delta restarts the paragraph.
      const content = message.content.slice(0, cursor.stepStart)
      cursor.needsBreak = content.trim().length > 0
      return {
        ...message,
        content,
        activity: activity.slice(0, cursor.activityStart),
        workMs: content.trim() ? message.workMs : undefined,
      }
    }
    case 'tool_start': {
      // Text the model wrote before calling tools is narration ("Let me check…"), not the answer:
      // move it into the timeline, like big chat apps do.
      const narration = message.content.slice(cursor.stepStart).trim()
      const items = [...activity]
      let content = message.content
      if (narration) {
        items.push({ kind: 'note', id: `n${cursor.seq++}`, text: narration })
        content = message.content.slice(0, cursor.stepStart).trimEnd()
        cursor.stepStart = content.length
        cursor.needsBreak = content.length > 0
      }
      items.push({
        kind: 'tool',
        id: event.id,
        name: event.name,
        label: event.label,
        status: 'running',
      })
      return {
        ...message,
        content,
        activity: items,
        workMs: content.trim() ? message.workMs : undefined,
      }
    }
    case 'tool_end':
      return {
        ...message,
        activity: activity.map((item) =>
          item.kind === 'tool' && item.id === event.id
            ? {
                ...item,
                status: event.ok ? 'done' : 'error',
                summary: event.summary,
                durationMs: event.durationMs,
              }
            : item,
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
        content: stripToolMarkup(message.content).trim(),
        workMs: message.workMs ?? elapsedSince(message.createdAt, now),
      }
    case 'error':
      return {
        ...message,
        status: 'error',
        error: event.message,
        workMs: message.workMs ?? elapsedSince(message.createdAt, now),
      }
  }
}
