import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'

import { renderWithProviders } from '@/test/render'

import { tradingHttp } from '../api/http'
import type { TradingOrder, TradingPair } from '../api/types'
import { OrdersStrip } from './orders-strip'

// Mutable server truth, read by the http-layer mock (hoisted for vi.mock).
const state = vi.hoisted(() => ({ openOrders: [] as TradingOrder[] }))

// Mock at the http boundary so BOTH direct calls and queryOptions closures
// (which capture the module-local tradingApi) see the mock.
vi.mock('@/features/trading/api/http', () => ({
  tradingHttp: {
    get: vi.fn(async (path: string) => {
      if (path.includes('/orders/open')) return state.openOrders
      if (path.includes('/orders/history')) return { items: [], total: 0 }
      if (path.includes('/trades/history')) return { items: [], total: 0 }
      return []
    }),
    post: vi.fn(async () => ({})),
    delete: vi.fn(async () => ({})),
    patch: vi.fn(async () => ({})),
  },
}))

const PAIR: TradingPair = {
  symbol: 'btcusdt',
  baseAsset: 'BTC',
  quoteAsset: 'USDT',
  status: 'trading',
  tickSize: '0.01',
  stepSize: '0.0001',
  minNotional: '5',
}

function order(orderId: string, overrides: Partial<TradingOrder> = {}): TradingOrder {
  return {
    orderId,
    pair: 'btcusdt',
    side: 'buy',
    type: 'limit',
    timeInForce: 'gtc',
    price: '50000.00',
    quantity: '0.001',
    filledQuantity: '0',
    status: 'new',
    createdAt: '2026-11-01T10:00:00Z',
    ...overrides,
  }
}

describe('OrdersStrip open-orders cancel flow', () => {
  it('renders seeded open orders and cancels one optimistically via the API', async () => {
    const first = order('11111111-1111-1111-1111-111111111111')
    const second = order('22222222-2222-2222-2222-222222222222', { side: 'sell' })
    state.openOrders = [first, second]

    const { queryClient } = renderWithProviders(<OrdersStrip pair={PAIR} isAuthenticated />)

    expect(await screen.findByText('Open orders (2)')).toBeInTheDocument()
    expect(screen.getByText('Buy')).toBeInTheDocument()
    expect(screen.getByText('Sell')).toBeInTheDocument()

    // Server truth drops the canceled order (as it would after the DELETE).
    vi.mocked(tradingHttp.delete).mockImplementation(async () => {
      state.openOrders = [second]
      return {}
    })

    await userEvent.click(screen.getByRole('button', { name: 'Cancel order 11111111' }))
    expect(tradingHttp.delete).toHaveBeenCalledWith(`/api/trading/orders/${first.orderId}`)

    // Optimistic onMutate removed the row from the cache immediately.
    expect(queryClient.getQueryData(['trading', 'orders', 'open', 'all'])).toEqual([second])
    expect(screen.queryByRole('button', { name: 'Cancel order 11111111' })).not.toBeInTheDocument()
    expect(await screen.findByText('Open orders (1)')).toBeInTheDocument()
  })

  it('hides order data behind the auth gate', async () => {
    renderWithProviders(<OrdersStrip pair={PAIR} isAuthenticated={false} />)
    expect(await screen.findByText('Log in to see your orders.')).toBeInTheDocument()
  })
})
