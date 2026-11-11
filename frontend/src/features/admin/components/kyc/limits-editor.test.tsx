import { screen, waitFor } from '@testing-library/react'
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

function limit(tier: string, action: string, period: string, limitUsd: number) {
  return { tier, action, period, limitUsd }
}

const seeded = [
  limit('0', 'trade', 'daily', 0),
  limit('0', 'trade', 'monthly', 0),
  limit('0', 'deposit', 'daily', 1000),
  limit('0', 'deposit', 'monthly', 10000),
  limit('0', 'withdraw', 'daily', 0),
  limit('0', 'withdraw', 'monthly', 0),
  limit('1', 'trade', 'daily', 5000),
  limit('1', 'trade', 'monthly', 50000),
  limit('1', 'deposit', 'daily', 20000),
  limit('1', 'deposit', 'monthly', 200000),
  limit('1', 'withdraw', 'daily', 2000),
  limit('1', 'withdraw', 'monthly', 10000),
  limit('2', 'trade', 'daily', 500000),
  limit('2', 'trade', 'monthly', 5000000),
  limit('2', 'deposit', 'daily', 200000),
  limit('2', 'deposit', 'monthly', 2000000),
  limit('2', 'withdraw', 'daily', 100000),
  limit('2', 'withdraw', 'monthly', 1000000),
]

const tier1TradeDaily = () => screen.getByLabelText(/daily \(usd\) — trade — tier 1/i)

beforeEach(() => {
  vi.clearAllMocks()
  vi.mocked(api.GET).mockResolvedValue({ data: seeded, response: ok } as never)
})

describe('LimitsEditorPage', () => {
  it('renders the tier × action matrix from the API; Save stays disabled until edited', async () => {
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

  it('blocks saving while any cell is not a non-negative number', async () => {
    renderWithProviders(<LimitsEditorPage />)
    const input = (await waitFor(() => tier1TradeDaily())) as HTMLInputElement

    await userEvent.clear(input)
    await userEvent.type(input, '-5')

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Enter a number greater than or equal to 0.',
    )
    expect(screen.getByRole('button', { name: 'Save limits' })).toBeDisabled()
    expect(vi.mocked(api.PUT)).not.toHaveBeenCalled()
  })

  it('saves the full matrix via PUT when values change', async () => {
    vi.mocked(api.PUT).mockResolvedValue({ data: seeded, response: ok } as never)
    renderWithProviders(<LimitsEditorPage />)
    const input = (await waitFor(() => tier1TradeDaily())) as HTMLInputElement

    await userEvent.clear(input)
    await userEvent.type(input, '7500')
    await userEvent.click(screen.getByRole('button', { name: 'Save limits' }))

    await waitFor(() => expect(vi.mocked(api.PUT)).toHaveBeenCalled())
    const [path, options] = vi.mocked(api.PUT).mock.calls[0] as unknown as [
      string,
      { body: { items: unknown[] } },
    ]
    expect(path).toBe('/api/kyc/admin/limits')
    const items = options.body.items
    expect(items).toHaveLength(18)
    expect(items).toContainEqual({ tier: 1, action: 'trade', period: 'daily', limitUsd: 7500 })
    expect(items).toContainEqual({
      tier: 2,
      action: 'withdraw',
      period: 'monthly',
      limitUsd: 1000000,
    })
  })
})
