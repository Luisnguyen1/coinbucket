import { describe, expect, it } from 'vitest'

import { applyAgentEvent, newCursor } from './agent-reducer'
import { drainEvents } from './agent-stream'
import type { AgentEvent, AgentMessage } from './agent-types'

const blank = (): AgentMessage => ({
  id: 'a1',
  role: 'assistant',
  content: '',
  createdAt: '2026-12-19T00:00:00Z',
  status: 'streaming',
  steps: [],
})

describe('drainEvents', () => {
  it('parses complete frames and keeps the partial remainder', () => {
    const events: AgentEvent[] = []
    const rest = drainEvents(
      'data: {"type":"delta","text":"Hel"}\n\ndata: {"type":"delta","text":"lo"}\n\ndata: {"type":"del',
      (e) => events.push(e),
    )
    expect(events).toEqual([
      { type: 'delta', text: 'Hel' },
      { type: 'delta', text: 'lo' },
    ])
    expect(rest).toBe('data: {"type":"del')
  })

  it('handles CRLF line endings and skips malformed frames', () => {
    const events: AgentEvent[] = []
    drainEvents('data: not-json\r\n\r\ndata: {"type":"step","index":1}\r\n\r\n', (e) =>
      events.push(e),
    )
    expect(events).toEqual([{ type: 'step', index: 1 }])
  })
})

describe('applyAgentEvent', () => {
  it('streams text, separates steps into paragraphs and tracks tools', () => {
    const cursor = newCursor()
    const run = (events: AgentEvent[]) =>
      events.reduce((m, e) => applyAgentEvent(m, e, cursor), blank())

    const message = run([
      { type: 'step', index: 0 },
      { type: 'delta', text: 'Let me check.' },
      {
        type: 'tool_start',
        id: 't1',
        name: 'analyze_coin',
        label: 'Analyzing BTC',
        arguments: { coin: 'BTC' },
      },
      {
        type: 'tool_end',
        id: 't1',
        name: 'analyze_coin',
        ok: true,
        summary: 'BTC: score 40',
        durationMs: 120,
        coins: [{ slug: 'bitcoin', symbol: 'BTC', name: 'Bitcoin', price: 100 }],
        link: { label: 'Bitcoin', href: '/coins/bitcoin' },
        mutated: null,
      },
      { type: 'step', index: 1 },
      { type: 'delta', text: 'BTC is bullish.' },
      {
        type: 'done',
        model: 'openrouter/free',
        usedFallback: false,
        coins: [],
        links: [],
        suggestions: ['Next?'],
        generatedAt: '2026-12-19T00:00:01Z',
      },
    ])

    expect(message.content).toBe('Let me check.\n\nBTC is bullish.')
    expect(message.status).toBe('done')
    expect(message.steps).toEqual([
      expect.objectContaining({ id: 't1', status: 'done', summary: 'BTC: score 40' }),
    ])
    expect(message.coins?.map((c) => c.slug)).toEqual(['bitcoin'])
    expect(message.links).toEqual([{ label: 'Bitcoin', href: '/coins/bitcoin' }])
    expect(message.suggestions).toEqual(['Next?'])
    expect(message.model).toBe('openrouter/free')
  })

  it('rolls back the current step on retry', () => {
    const cursor = newCursor()
    let message = blank()
    for (const event of [
      { type: 'step', index: 0 },
      { type: 'delta', text: 'First answer.' },
      { type: 'step', index: 1 },
      { type: 'delta', text: 'partial from a failing model' },
      { type: 'retry', reason: 'http_429' },
      { type: 'delta', text: 'Clean retry.' },
    ] satisfies AgentEvent[]) {
      message = applyAgentEvent(message, event, cursor)
    }
    expect(message.content).toBe('First answer.\n\nClean retry.')
  })

  it('marks errors', () => {
    const message = applyAgentEvent(blank(), { type: 'error', message: 'boom' }, newCursor())
    expect(message.status).toBe('error')
    expect(message.error).toBe('boom')
  })
})
