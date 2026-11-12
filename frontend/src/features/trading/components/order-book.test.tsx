import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'

import { renderWithProviders } from '@/test/render'

// jsdom has no layout: render every row (the real virtualizer needs box metrics).
vi.mock('@tanstack/react-virtual', () => ({
  useVirtualizer: ({ count }: { count: number }) => ({
    getTotalSize: () => count * 22,
    getVirtualItems: () =>
      Array.from({ length: count }, (_, index) => ({ key: index, index, start: index * 22 })),
  }),
}))

import type { TradingDepth, TradingPair } from '../api/types'
import { OrderBook } from './order-book'

const PAIR: TradingPair = {
  symbol: 'BTCUSDT',
  baseAsset: 'BTC',
  quoteAsset: 'USDT',
  status: 'trading',
  tickSize: '0.01',
  stepSize: '0.0001',
  minNotional: '5',
}

const DEPTH: TradingDepth = {
  pair: 'BTCUSDT',
  lastSequence: 12,
  bids: [
    ['99.00', '1'],
    ['98.00', '2'],
    ['97.00', '3'],
  ],
  asks: [
    ['100.00', '1'],
    ['101.00', '2'],
    ['102.00', '3'],
  ],
}

describe('OrderBook', () => {
  it('renders virtualized rows with prices, quantities and cumulative depth bars', async () => {
    renderWithProviders(
      <OrderBook
        pair={PAIR}
        depth={DEPTH}
        level={20}
        onLevelChange={vi.fn()}
        ticker={undefined}
        onPriceClick={vi.fn()}
      />,
    )

    // The memory router commits async — await the first rows.
    const rows = await screen.findAllByTestId('book-row')
    expect(rows).toHaveLength(6) // 3 asks + 3 bids

    const bidRows = rows.filter((row) => row.dataset.side === 'bid')
    const askRows = rows.filter((row) => row.dataset.side === 'ask')
    expect(bidRows).toHaveLength(3)
    expect(askRows).toHaveLength(3)

    // Cumulative quantities: bids 1 / 3 / 6 — visible in the row text.
    expect(bidRows[0]).toHaveTextContent('99.00')
    expect(bidRows[0]).toHaveTextContent('1.0000')
    expect(bidRows[2]).toHaveTextContent('6.0000')

    // Depth bars: width grows with the cumulative share (best = 1/6, deepest = 100%).
    const bars = bidRows.map((row) => row.querySelector('[data-testid="depth-bar"]') as HTMLElement)
    expect(bars[0]!.style.width).toBe('17%')
    expect(bars[1]!.style.width).toBe('50%')
    expect(bars[2]!.style.width).toBe('100%')
    expect(bars[0]).toHaveClass('bg-up/10')
    expect(askRows[0]!.querySelector('[data-testid="depth-bar"]')).toHaveClass('bg-down/10')
  })

  it('fills the order-form price when a row is clicked', async () => {
    const onPriceClick = vi.fn()
    renderWithProviders(
      <OrderBook
        pair={PAIR}
        depth={DEPTH}
        level={20}
        onLevelChange={vi.fn()}
        ticker={undefined}
        onPriceClick={onPriceClick}
      />,
    )

    await userEvent.click((await screen.findAllByTestId('book-row'))[5]!) // deepest bid: 97.00
    expect(onPriceClick).toHaveBeenCalledWith('97.00')
  })

  it('shows the spread row from best bid/ask', async () => {
    renderWithProviders(
      <OrderBook
        pair={PAIR}
        depth={DEPTH}
        level={20}
        onLevelChange={vi.fn()}
        ticker={undefined}
        onPriceClick={vi.fn()}
      />,
    )
    // Spread cell: "Spread 1.00" (100.00 − 99.00, tick-formatted). Match the
    // span only — the wrapper div carries the same text via its children.
    expect(
      await screen.findByText(
        (_, element) => element?.tagName === 'SPAN' && element.textContent === 'Spread 1.00',
      ),
    ).toBeInTheDocument()
  })

  it('renders a skeleton while the book is unsynced', async () => {
    renderWithProviders(
      <OrderBook
        pair={PAIR}
        depth={null}
        level={20}
        onLevelChange={vi.fn()}
        ticker={undefined}
        onPriceClick={vi.fn()}
      />,
    )
    expect(await screen.findByTestId('book-skeleton')).toBeInTheDocument()
  })
})
