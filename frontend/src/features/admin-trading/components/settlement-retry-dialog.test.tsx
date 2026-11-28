import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { api } from '@/lib/api/client'
import type * as apiClient from '@/lib/api/client'
import type { SettlementJob } from '@/lib/api/types'
import { renderWithProviders } from '@/test/render'

import { RETRY_REASON_MIN, SettlementRetryDialog } from './settlement-retry-dialog'

vi.mock('@/lib/api/client', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof apiClient
  return { ...actual, api: { GET: vi.fn(), PUT: vi.fn(), POST: vi.fn() } }
})

const ok = { ok: true } as Response

const job: SettlementJob = {
  tradeId: '11111111-1111-1111-1111-111111111111',
  pair: 'BTCUSDT',
  price: '65000.5',
  quantity: '0.125',
  executedAt: '2026-11-28T09:00:00Z',
  settledAt: null,
  ageSeconds: 90,
}

function renderDialog(onOpenChange = vi.fn()) {
  return {
    onOpenChange,
    ...renderWithProviders(<SettlementRetryDialog job={job} open onOpenChange={onOpenChange} />),
  }
}

beforeEach(() => {
  vi.clearAllMocks()
  vi.mocked(api.POST).mockResolvedValue({ data: undefined, response: ok } as never)
})

describe('SettlementRetryDialog', () => {
  it('requires a reason of at least the backend minimum', async () => {
    renderDialog()
    const dialog = await screen.findByRole('dialog')

    expect(within(dialog).getByText(/11111111/)).toBeInTheDocument()
    await userEvent.type(within(dialog).getByLabelText(/Reason/), 'too short')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Retry' }))

    expect(
      await within(dialog).findByText(
        `The reason must be at least ${RETRY_REASON_MIN} characters.`,
      ),
    ).toBeInTheDocument()
    expect(vi.mocked(api.POST)).not.toHaveBeenCalled()
  })

  it('posts the trimmed reason and closes on success', async () => {
    const { onOpenChange } = renderDialog()
    const dialog = await screen.findByRole('dialog')

    await userEvent.type(within(dialog).getByLabelText(/Reason/), '  ledger timeout on settle  ')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Retry' }))

    await waitFor(() =>
      expect(vi.mocked(api.POST)).toHaveBeenCalledWith(
        '/api/admin/trading/settlements/{tradeId}/retry',
        {
          params: { path: { tradeId: job.tradeId } },
          body: { reason: 'ledger timeout on settle' },
        },
      ),
    )
    await waitFor(() => expect(onOpenChange).toHaveBeenCalledWith(false))
  })

  it('shows the API message for an unmapped failure and stays open', async () => {
    vi.mocked(api.POST).mockResolvedValue({
      error: { code: 'Trading.Unknown', title: 'Boom' },
      response: { ok: false, status: 500, headers: new Headers() },
    } as never)
    const { onOpenChange } = renderDialog()
    const dialog = await screen.findByRole('dialog')

    await userEvent.type(within(dialog).getByLabelText(/Reason/), 'ledger timeout on settle')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Retry' }))

    expect(await within(dialog).findByText('The action failed: Boom')).toBeInTheDocument()
    expect(onOpenChange).not.toHaveBeenCalledWith(false)
  })

  it('closes without calling the API when cancelled', async () => {
    const { onOpenChange } = renderDialog()
    const dialog = await screen.findByRole('dialog')

    await userEvent.click(within(dialog).getByRole('button', { name: 'Cancel' }))

    expect(onOpenChange).toHaveBeenCalledWith(false)
    expect(vi.mocked(api.POST)).not.toHaveBeenCalled()
  })
})
