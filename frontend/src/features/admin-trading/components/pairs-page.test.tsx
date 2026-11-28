import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { api } from '@/lib/api/client'
import type * as apiClient from '@/lib/api/client'
import type { AdminPair } from '@/lib/api/types'
import { renderWithProviders } from '@/test/render'

import { PairsPage } from './pairs-page'

vi.mock('@/lib/api/client', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof apiClient
  return { ...actual, api: { GET: vi.fn(), PUT: vi.fn(), POST: vi.fn() } }
})

const ok = { ok: true } as Response

function pair(overrides: Partial<AdminPair> = {}): AdminPair {
  return {
    symbol: 'BTCUSDT',
    baseAsset: 'BTC',
    quoteAsset: 'USDT',
    status: 'trading',
    tickSize: '0.01',
    stepSize: '0.00001',
    minNotional: '5',
    bandPercent: '10',
    createdAt: '2026-10-01T08:00:00Z',
    updatedAt: '2026-11-01T08:30:00Z',
    ...overrides,
  }
}

beforeEach(() => {
  vi.clearAllMocks()
  vi.mocked(api.GET).mockResolvedValue({ data: [pair()], response: ok } as never)
})

describe('PairsPage', () => {
  it('renders pairs with status and halts one through the confirmation dialog', async () => {
    vi.mocked(api.PUT).mockResolvedValue({
      data: pair({ status: 'halted' }),
      response: ok,
    } as never)
    renderWithProviders(<PairsPage />)

    expect(await screen.findByText('BTCUSDT')).toBeInTheDocument()
    expect(screen.getByText('1 trading · 0 halted')).toBeInTheDocument()
    expect(screen.getByText('Trading')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Open actions for BTCUSDT' }))
    await userEvent.click(await screen.findByRole('menuitem', { name: 'Halt' }))

    expect(await screen.findByText('Halt BTCUSDT?')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Halt' }))

    await waitFor(() =>
      expect(vi.mocked(api.PUT)).toHaveBeenCalledWith('/api/trading/admin/pairs/{symbol}', {
        params: { path: { symbol: 'BTCUSDT' } },
        body: {
          tickSize: null,
          stepSize: null,
          minNotional: null,
          bandPercent: null,
          status: 'halted',
        },
      }),
    )
  })

  it('validates the create form before calling the API', async () => {
    renderWithProviders(<PairsPage />)
    await screen.findByText('BTCUSDT')

    await userEvent.click(screen.getByRole('button', { name: 'Create pair' }))
    const dialog = await screen.findByRole('dialog')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Create pair' }))

    expect(await within(dialog).findByText('Enter Symbol.')).toBeInTheDocument()
    expect(within(dialog).getByText('Enter Tick size.')).toBeInTheDocument()
    expect(vi.mocked(api.POST)).not.toHaveBeenCalled()
  })

  it('creates a pair with normalized symbols and an optional band', async () => {
    vi.mocked(api.POST).mockResolvedValue({
      data: pair({ symbol: 'ETHUSDT', baseAsset: 'ETH', quoteAsset: 'USDT' }),
      response: ok,
    } as never)
    renderWithProviders(<PairsPage />)
    await screen.findByText('BTCUSDT')

    await userEvent.click(screen.getByRole('button', { name: 'Create pair' }))
    const dialog = await screen.findByRole('dialog')

    await userEvent.type(within(dialog).getByLabelText('Symbol'), 'ethusdt')
    await userEvent.type(within(dialog).getByLabelText('Base asset'), 'eth')
    await userEvent.type(within(dialog).getByLabelText('Quote asset'), 'usdt')
    await userEvent.type(within(dialog).getByLabelText('Tick size'), '0.01')
    await userEvent.type(within(dialog).getByLabelText('Step size'), '0.0001')
    await userEvent.type(within(dialog).getByLabelText('Min notional'), '5')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Create pair' }))

    await waitFor(() =>
      expect(vi.mocked(api.POST)).toHaveBeenCalledWith('/api/trading/admin/pairs', {
        body: {
          symbol: 'ETHUSDT',
          baseAsset: 'ETH',
          quoteAsset: 'USDT',
          tickSize: '0.01',
          stepSize: '0.0001',
          minNotional: '5',
          bandPercent: null,
        },
      }),
    )
  })
})
