import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { api } from '@/lib/api/client'
import type * as apiClient from '@/lib/api/client'
import type { SettlementJob } from '@/lib/api/types'
import { renderWithProviders } from '@/test/render'

import { SettlementsPage, type SettlementsSearchState } from './settlements-page'

vi.mock('@/lib/api/client', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof apiClient
  return { ...actual, api: { GET: vi.fn(), PUT: vi.fn(), POST: vi.fn() } }
})

const ok = { ok: true } as Response

const failedJob: SettlementJob = {
  tradeId: '11111111-1111-1111-1111-111111111111',
  pair: 'BTCUSDT',
  price: '65000.5',
  quantity: '0.125',
  executedAt: '2026-11-28T09:00:00Z',
  settledAt: null,
  ageSeconds: 90,
}

const settledJob: SettlementJob = {
  tradeId: '22222222-2222-2222-2222-222222222222',
  pair: 'ETHUSDT',
  price: '3200',
  quantity: '2',
  executedAt: '2026-11-28T08:00:00Z',
  settledAt: '2026-11-28T08:00:05Z',
  ageSeconds: 30,
}

const search: SettlementsSearchState = { status: 'failed', page: 1 }

function renderPage(onSearchChange = vi.fn()) {
  return {
    onSearchChange,
    ...renderWithProviders(<SettlementsPage search={search} onSearchChange={onSearchChange} />),
  }
}

beforeEach(() => {
  vi.clearAllMocks()
  vi.mocked(api.GET).mockResolvedValue({
    data: { items: [failedJob, settledJob], page: 1, pageSize: 25, totalCount: 30 },
    response: ok,
  } as never)
})

describe('SettlementsPage', () => {
  it('renders jobs with their settlement state and pagination', async () => {
    renderPage()

    expect(await screen.findByRole('heading', { name: 'Settlements' })).toBeInTheDocument()

    const failedRow = (await screen.findByText('BTCUSDT')).closest('tr')
    expect(failedRow).not.toBeNull()
    expect(within(failedRow!).getByText('11111111')).toBeInTheDocument()
    expect(within(failedRow!).getByText('Pending')).toBeInTheDocument()
    expect(within(failedRow!).getByRole('button', { name: 'Retry' })).toBeInTheDocument()

    const settledRow = screen.getByText('ETHUSDT').closest('tr')
    expect(settledRow).not.toBeNull()
    expect(within(settledRow!).getByText('Settled')).toBeInTheDocument()
    expect(within(settledRow!).queryByRole('button', { name: 'Retry' })).not.toBeInTheDocument()

    expect(screen.getByText('1 / 2')).toBeInTheDocument()
  })

  it('shows the empty state when the filter has no jobs', async () => {
    vi.mocked(api.GET).mockResolvedValue({
      data: { items: [], page: 1, pageSize: 25, totalCount: 0 },
      response: ok,
    } as never)
    renderPage()

    expect(await screen.findByText('No settlement jobs.')).toBeInTheDocument()
  })

  it('moves to the first page when the status filter changes', async () => {
    const { onSearchChange } = renderPage()
    await screen.findByText('BTCUSDT')

    await userEvent.click(screen.getByRole('tab', { name: 'All' }))

    expect(onSearchChange).toHaveBeenCalledWith({ status: 'all', page: 1 })
  })

  it('retries a failed job with a validated reason', async () => {
    vi.mocked(api.POST).mockResolvedValue({ data: undefined, response: ok } as never)
    renderPage()
    await screen.findByText('BTCUSDT')

    const failedRow = screen.getByText('BTCUSDT').closest('tr')!
    await userEvent.click(within(failedRow).getByRole('button', { name: 'Retry' }))

    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText('Retry settlement')).toBeInTheDocument()

    await userEvent.click(within(dialog).getByRole('button', { name: 'Retry' }))
    expect(
      await within(dialog).findByText('The reason must be at least 10 characters.'),
    ).toBeInTheDocument()
    expect(vi.mocked(api.POST)).not.toHaveBeenCalled()

    await userEvent.type(within(dialog).getByLabelText(/Reason/), 'ledger timeout on settle')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Retry' }))

    await waitFor(() =>
      expect(vi.mocked(api.POST)).toHaveBeenCalledWith(
        '/api/admin/trading/settlements/{tradeId}/retry',
        {
          params: { path: { tradeId: failedJob.tradeId } },
          body: { reason: 'ledger timeout on settle' },
        },
      ),
    )
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())
  })

  it('keeps the dialog open and explains a mapped server failure', async () => {
    vi.mocked(api.POST).mockResolvedValue({
      error: { code: 'Trading.SettlementFailed', title: 'Settlement failed' },
      response: { ok: false, status: 422, headers: new Headers() },
    } as never)
    renderPage()
    await screen.findByText('BTCUSDT')

    await userEvent.click(
      within(screen.getByText('BTCUSDT').closest('tr')!).getByRole('button', { name: 'Retry' }),
    )
    const dialog = await screen.findByRole('dialog')

    await userEvent.type(within(dialog).getByLabelText(/Reason/), 'ledger timeout on settle')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Retry' }))

    expect(
      await within(dialog).findByText('Settlement failed; check the logs for details.'),
    ).toBeInTheDocument()
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })
})
