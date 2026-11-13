import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type * as Router from '@tanstack/react-router'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { renderWithProviders } from '@/test/render'

import { RECENT_SEARCHES_KEY } from '../hooks/use-recent-searches'

// cmdk measures its list with ResizeObserver and scrolls the selected item into
// view — jsdom implements neither.
class ResizeObserverStub {
  observe() {}
  unobserve() {}
  disconnect() {}
}
vi.stubGlobal('ResizeObserver', ResizeObserverStub)
Element.prototype.scrollIntoView = () => {}

// Fake coin universe the mocked market API filters by name/symbol substring.
const COINS = [
  { id: '1', slug: 'bitcoin', symbol: 'BTC', name: 'Bitcoin', imageUrl: null },
  { id: '2', slug: 'ethereum', symbol: 'ETH', name: 'Ethereum', imageUrl: null },
  { id: '3', slug: 'tether', symbol: 'USDT', name: 'Tether', imageUrl: null },
]

const GET = vi.fn()
vi.mock('@/lib/api/client', () => ({
  api: { GET: (...args: unknown[]) => GET(...args) },
  unwrap: (promise: Promise<{ data?: unknown }>) => promise.then((r) => r.data),
}))

const navigateMock = vi.fn()
vi.mock('@tanstack/react-router', async (importOriginal) => {
  const actual = await importOriginal<typeof Router>()
  return { ...actual, useNavigate: () => navigateMock }
})

// Server-side search semantics: substring over name and symbol.
GET.mockImplementation(async (_path: string, opts: { params: { query: { search?: string } } }) => {
  const q = (opts.params.query.search ?? '').toLowerCase()
  const items = COINS.filter(
    (c) => c.name.toLowerCase().includes(q) || c.symbol.toLowerCase().includes(q),
  )
  return { data: { items, page: 1, pageSize: 8, totalCount: items.length }, response: { ok: true } }
})

import { Omnibox } from './omnibox'

async function openPalette() {
  await userEvent.click(await screen.findByRole('button', { name: 'Open quick search' }))
}

describe('Omnibox palette (LST-005)', () => {
  beforeEach(() => {
    localStorage.clear()
    GET.mockClear()
    navigateMock.mockReset()
  })

  it('shows recent searches from localStorage when the query is empty', async () => {
    localStorage.setItem(
      RECENT_SEARCHES_KEY,
      JSON.stringify([{ slug: 'bitcoin', name: 'Bitcoin', symbol: 'BTC' }]),
    )
    renderWithProviders(<Omnibox />)
    await openPalette()

    // Matched text is highlighted in the brand amber, so rows are asserted by
    // role + accessible name rather than a single text node.
    expect(await screen.findByRole('option', { name: /bitcoin/i })).toBeVisible()
    expect(GET).not.toHaveBeenCalled()
  })

  it('debounces the query and shows matching coins from the API', async () => {
    renderWithProviders(<Omnibox />)
    await openPalette()

    const input = screen.getByPlaceholderText('Search coins by name or symbol…')
    await userEvent.type(input, 'ethere')

    expect(await screen.findByRole('option', { name: /ethereum/i })).toBeVisible()
    // The settled result set is exactly Ethereum — "tether" also contains
    // "eth"/"ethe", so the settled query must be the full "ethere".
    await waitFor(() =>
      expect(screen.queryByRole('option', { name: /tether/i })).not.toBeInTheDocument(),
    )
    expect(screen.queryByRole('option', { name: /bitcoin/i })).not.toBeInTheDocument()
    // Searches happen per settled query, never per keystroke.
    const searches = GET.mock.calls.map((call) => call[1]?.params?.query?.search)
    expect(searches[searches.length - 1]).toBe('ethere')
    expect(searches.length).toBeLessThanOrEqual(2)
  })

  it('shows the empty state when the API finds nothing', async () => {
    renderWithProviders(<Omnibox />)
    await openPalette()

    await userEvent.type(screen.getByPlaceholderText('Search coins by name or symbol…'), 'zzz')
    expect(await screen.findByText('No coins found.')).toBeVisible()
  })

  it('navigates to the coin page on Enter and remembers the pick', async () => {
    renderWithProviders(<Omnibox />)
    await openPalette()

    await userEvent.type(screen.getByPlaceholderText('Search coins by name or symbol…'), 'teth')
    await screen.findByRole('option', { name: /tether/i })
    await userEvent.keyboard('{Enter}')

    expect(navigateMock).toHaveBeenCalledWith({
      to: '/coins/$slug',
      params: { slug: 'tether' },
    })
    expect(JSON.parse(localStorage.getItem(RECENT_SEARCHES_KEY) ?? '[]')[0]).toMatchObject({
      slug: 'tether',
    })
  })
})
