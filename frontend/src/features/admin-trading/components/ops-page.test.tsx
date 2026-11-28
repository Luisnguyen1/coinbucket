import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { api } from '@/lib/api/client'
import type * as apiClient from '@/lib/api/client'
import type { ExchangeOpsOverview } from '@/lib/api/types'
import { renderWithProviders } from '@/test/render'

import { OpsPage } from './ops-page'

vi.mock('@/lib/api/client', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof apiClient
  return { ...actual, api: { GET: vi.fn(), PUT: vi.fn(), POST: vi.fn() } }
})

const ok = { ok: true } as Response

const overview: ExchangeOpsOverview = {
  generatedAt: '2026-11-28T09:15:00Z',
  engineEnabled: true,
  pairs: [
    {
      symbol: 'BTCUSDT',
      status: 'trading',
      engine: {
        available: true,
        recovering: false,
        lastSequence: 1234,
        lastSnapshotSequence: 1200,
        queueDepth: 3,
        commandLatencyP50Ms: 1.25,
        commandLatencyP99Ms: 8.5,
        lastCommandAt: '2026-11-28T09:14:58Z',
      },
      projectionLag: 2,
      volume24h: '12.5',
      quoteVolume24h: '812345.67',
      tradeCount24h: 321,
      openOrders: { bidCount: 4, askCount: 5, bidNotional: '1000', askNotional: '1200' },
    },
    {
      symbol: 'ETHUSDT',
      status: 'halted',
      engine: {
        available: false,
        recovering: true,
        lastSequence: 88,
        lastSnapshotSequence: 88,
        queueDepth: 0,
        commandLatencyP50Ms: 0,
        commandLatencyP99Ms: 0,
        lastCommandAt: null,
      },
      projectionLag: 0,
      volume24h: '0',
      quoteVolume24h: '0',
      tradeCount24h: 0,
      openOrders: { bidCount: 0, askCount: 0, bidNotional: '0', askNotional: '0' },
    },
  ],
  settlement: { pending: 3, failed: 1, oldestPendingAgeSeconds: 120 },
  alerts: [
    {
      severity: 'Critical',
      code: 'settlement.failed',
      message: '1 trade has not settled for more than 60 seconds.',
      symbol: 'BTCUSDT',
    },
  ],
}

beforeEach(() => {
  vi.clearAllMocks()
  vi.mocked(api.GET).mockResolvedValue({ data: overview, response: ok } as never)
})

describe('OpsPage', () => {
  it('renders engine health, alerts and volume from the overview endpoint', async () => {
    renderWithProviders(<OpsPage />)

    expect(await screen.findByRole('heading', { name: 'Exchange operations' })).toBeInTheDocument()
    expect(await screen.findByText('2 trading pairs')).toBeInTheDocument()
    expect(screen.getByText('Running')).toBeInTheDocument()
    expect(screen.getByText('Pending settlements')).toBeInTheDocument()
    expect(screen.getByText('1 failed jobs')).toBeInTheDocument()

    expect(screen.getByText('Operations alerts (1)')).toBeInTheDocument()
    expect(
      screen.getByText('1 trade has not settled for more than 60 seconds.'),
    ).toBeInTheDocument()

    expect(screen.getByRole('heading', { name: 'Engine health' })).toBeInTheDocument()
    expect(screen.getByText('Available')).toBeInTheDocument()
    expect(screen.getByText('Recovering')).toBeInTheDocument()
    expect(screen.getByText('Halted')).toBeInTheDocument()

    expect(screen.getByRole('heading', { name: 'Volume by pair' })).toBeInTheDocument()
    expect(screen.getAllByText('BTCUSDT')).toHaveLength(3)

    expect(screen.getByRole('link', { name: /View settlements/ })).toHaveAttribute(
      'href',
      '/admin/trading/settlements?status=failed&page=1',
    )
  })

  it('shows the all-clear banner when there are no alerts', async () => {
    vi.mocked(api.GET).mockResolvedValue({
      data: { ...overview, alerts: [] },
      response: ok,
    } as never)
    renderWithProviders(<OpsPage />)

    expect(await screen.findByText('No operations alerts.')).toBeInTheDocument()
    expect(screen.queryByText(/Operations alerts/)).not.toBeInTheDocument()
  })

  it('refreshes the overview on demand', async () => {
    renderWithProviders(<OpsPage />)
    await screen.findByText('2 trading pairs')

    await userEvent.click(screen.getByRole('button', { name: 'Refresh' }))

    await waitFor(() => expect(vi.mocked(api.GET)).toHaveBeenCalledTimes(2))
  })

  it('renders the error state and retries the failed query', async () => {
    vi.mocked(api.GET).mockRejectedValueOnce(new Error('overview unavailable'))
    renderWithProviders(<OpsPage />)

    expect(await screen.findByText('Could not load data: overview unavailable')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Retry' }))

    expect(await screen.findByText('2 trading pairs')).toBeInTheDocument()
  })
})
