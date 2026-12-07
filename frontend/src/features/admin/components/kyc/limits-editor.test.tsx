import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { api } from '@/lib/api/client'
import type * as apiClient from '@/lib/api/client'
import { renderWithProviders } from '@/test/render'

import { LimitsEditorPage } from './limits-editor'

vi.mock('@/lib/api/client', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof apiClient
  return { ...actual, api: { GET: vi.fn(), PUT: vi.fn(), POST: vi.fn() } }
})

const ok = { ok: true } as Response

const TIERS = ['Tier0', 'Tier1', 'Tier2'] as const
const OPERATIONS = ['Trade', 'Deposit', 'Withdrawal'] as const
const PERIODS = ['Daily', 'Monthly'] as const

/** Caps keyed by tier so the seeded matrix mirrors the API's monotonic shape. */
const CAPS: Record<(typeof TIERS)[number], Record<(typeof OPERATIONS)[number], [string, string]>> = {
  Tier0: { Trade: ['0', '0'], Deposit: ['1000', '10000'], Withdrawal: ['0', '0'] },
  Tier1: { Trade: ['5000', '50000'], Deposit: ['20000', '200000'], Withdrawal: ['2000', '10000'] },
  Tier2: {
    Trade: ['500000', '5000000'],
    Deposit: ['200000', '2000000'],
    Withdrawal: ['100000', '1000000'],
  },
}

const seeded = TIERS.flatMap((tier) =>
  OPERATIONS.flatMap((operation) =>
    PERIODS.map((period, index) => ({
      tier,
      operation,
      period,
      maxAmountUsd: CAPS[tier][operation][index],
      updatedAt: '2026-12-01T00:00:00Z',
      updatedBy: null,
    })),
  ),
)

const tier1TradeDaily = () => screen.getByLabelText(/daily \(usd\) — trade — tier 1/i)

beforeEach(() => {
  vi.clearAllMocks()
  vi.mocked(api.GET).mockResolvedValue({ data: seeded, response: ok } as never)
})

describe('LimitsEditorPage', () => {
  it('renders the tier × operation matrix from the API; Save stays disabled until edited', async () => {
    renderWithProviders(<LimitsEditorPage />)

    const input = await waitFor(() => {
      const found = tier1TradeDaily() as HTMLInputElement
      expect(found.value).toBe('5000')
      return found
    })
    expect(screen.getByRole('button', { name: 'Save limits' })).toBeDisabled()

    await userEvent.clear(input)
    await userEvent.type(input, '7500')
    expect(screen.getByRole('button', { name: 'Save limits' })).toBeEnabled()
  })

  it('blocks saving while any cell is not a non-negative amount', async () => {
    renderWithProviders(<LimitsEditorPage />)
    const input = (await waitFor(() => tier1TradeDaily())) as HTMLInputElement

    await userEvent.clear(input)
    await userEvent.type(input, '-5')

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Use digits with up to 2 decimals, or leave blank for unlimited.',
    )
    expect(screen.getByRole('button', { name: 'Save limits' })).toBeDisabled()
    expect(vi.mocked(api.PUT)).not.toHaveBeenCalled()
  })

  it('rejects a higher tier below the lower tier and monthly below daily', async () => {
    renderWithProviders(<LimitsEditorPage />)
    const daily = (await waitFor(() => tier1TradeDaily())) as HTMLInputElement

    await userEvent.clear(daily)
    await userEvent.type(daily, '600000')

    expect(await screen.findByText('A higher tier cannot have a lower limit.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save limits' })).toBeDisabled()

    await userEvent.clear(daily)
    await userEvent.type(daily, '5000')
    const monthly = screen.getByLabelText(/monthly \(usd\) — trade — tier 1/i)
    await userEvent.clear(monthly)
    await userEvent.type(monthly, '1000')

    expect(
      await screen.findByText('The monthly limit must be at least the daily limit.'),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Save limits' })).toBeDisabled()
  })

  it('requires a reason and PUTs only the changed rows', async () => {
    vi.mocked(api.PUT).mockResolvedValue({ data: seeded, response: ok } as never)
    renderWithProviders(<LimitsEditorPage />)
    const input = (await waitFor(() => tier1TradeDaily())) as HTMLInputElement

    await userEvent.clear(input)
    await userEvent.type(input, '7500')
    await userEvent.click(screen.getByRole('button', { name: 'Save limits' }))

    const dialog = await screen.findByRole('dialog')
    expect(within(dialog).getByText('Reason for changing limits')).toBeInTheDocument()
    const confirm = within(dialog).getByRole('button', { name: 'Confirm and save' })
    expect(confirm).toBeDisabled()

    await userEvent.type(
      within(dialog).getByLabelText('Reason'),
      'Quarterly compliance review',
    )
    expect(confirm).toBeEnabled()
    await userEvent.click(confirm)

    await waitFor(() => expect(vi.mocked(api.PUT)).toHaveBeenCalled())
    const [path, options] = vi.mocked(api.PUT).mock.calls[0] as unknown as [
      string,
      { body: { limits: unknown[]; reason: string } },
    ]
    expect(path).toBe('/api/admin/kyc/limits')
    expect(options.body.reason).toBe('Quarterly compliance review')
    expect(options.body.limits).toEqual([
      { tier: 'Tier1', operation: 'Trade', period: 'Daily', maxAmountUsd: '7500' },
    ])
  })
})
