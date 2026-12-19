import { ApiError, authFetch } from '@/lib/api/client'
import type { ProblemDetails } from '@/lib/api/types'

import type { AgentChatRequest, AgentEvent } from './agent-types'

/**
 * POSTs a chat turn to the agent and invokes `onEvent` for every server-sent event as it arrives.
 * Resolves when the stream ends; rejects with `ApiError` for non-2xx answers (validation, 429...).
 * Abort via `signal` to stop generation.
 */
export async function streamAgentChat(
  body: AgentChatRequest,
  onEvent: (event: AgentEvent) => void,
  signal?: AbortSignal,
): Promise<void> {
  const request = new Request(`${window.location.origin}/api/market/agent/chat`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Accept: 'text/event-stream' },
    body: JSON.stringify(body),
    credentials: 'include',
    signal,
  })

  const response = await authFetch(request)
  if (!response.ok) {
    let problem: ProblemDetails | undefined
    try {
      problem = (await response.json()) as ProblemDetails
    } catch {
      problem = undefined
    }
    const retryAfter = Number(response.headers.get('Retry-After'))
    throw new ApiError(response.status, problem, Number.isFinite(retryAfter) ? retryAfter : null)
  }

  if (!response.body) return

  const reader = response.body.pipeThrough(new TextDecoderStream()).getReader()
  let buffer = ''
  for (;;) {
    const { value, done } = await reader.read()
    if (done) break
    buffer += value
    buffer = drainEvents(buffer, onEvent)
  }
  // Flush a final event that was not followed by a blank line.
  drainEvents(`${buffer}\n\n`, onEvent)
}

/** Parses complete SSE frames out of `buffer`, returns the unconsumed remainder. */
export function drainEvents(buffer: string, onEvent: (event: AgentEvent) => void): string {
  const normalized = buffer.replace(/\r\n/g, '\n')
  const frames = normalized.split('\n\n')
  const rest = frames.pop() ?? ''
  for (const frame of frames) {
    const data = frame
      .split('\n')
      .filter((line) => line.startsWith('data:'))
      .map((line) => line.slice(5).replace(/^ /, ''))
      .join('\n')
    if (!data) continue
    try {
      onEvent(JSON.parse(data) as AgentEvent)
    } catch {
      // Ignore malformed frames; the stream continues.
    }
  }
  return rest
}
