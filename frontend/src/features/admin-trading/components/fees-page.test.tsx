import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { api } from '@/lib/api/client'
import type * as apiClient from '@/lib/api/client'
import type { FeeTier } from '@/lib/api/types'
import { renderWithProviders } from '@/test/render'

import { FeesPage } from './fees-page'

vi.mock('@/lib/api/client', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof apiClient
  return { ...actual, api: { GET: vi.fn(), PUT: vi.fn(), POST: vi.fn() } }
})

const ok = { ok: true } as Response

const seeded: FeeTier[] = [
  { tier: 0, volumeThresholdUsd: '0', makerBps: 10, takerBps: 10 },
  { tier: 1, volumeThresholdUsd: '100000', makerBps: 8, takerBps: 10 },
  { tier: 2, volumeThresholdUsd: '1000000', makerBps: 6, takerBps: 8 },
]

beforeEach(() => {
  vi.clearAllMocks()
  vi.mocked(api.GET).mockResolvedValue({ data: seeded, response: ok } as never)
})

describe('FeesPage', () => {
  it('renders every tier and keeps Save disabled until a rate changes', async () => {
    renderWithProviders(<FeesPage />)

    const maker = (await screen.findByLabelText('Maker fee for tier 1 (bps)')) as HTMLInputElement
    expect(maker.value).toBe('8')
    expect(screen.getAllByText('0.08%')).toHaveLength(2)
    expect(screen.getByRole('button', { name: 'Save fee schedule' })).toBeDisabled()

    await userEvent.clear(maker)
    await userEvent.type(maker, '7')
    expect(screen.getByRole('button', { name: 'Save fee schedule' })).toBeEnabled()
  })

  it('blocks saving while a rate is outside 0..500 bps', async () => {
    renderWithProviders(<FeesPage />)
    const maker = (await screen.findByLabelText('Maker fee for tier 1 (bps)')) as HTMLInputElement

    await userEvent.clear(maker)
    await userEvent.type(maker, '501')

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Fees must be whole numbers from 0 to 500 bps.',
    )
    expect(screen.getByRole('button', { name: 'Save fee schedule' })).toBeDisabled()
    expect(vi.mocked(api.PUT)).not.toHaveBeenCalled()
  })

  it('saves only the changed tiers via PUT', async () => {
    vi.mocked(api.PUT).mockResolvedValue({
      data: seeded.map((fee) => (fee.tier === 1 ? { ...fee, makerBps: 7 } : fee)),
      response: ok,
    } as never)
    renderWithProviders(<FeesPage />)
    const maker = (await screen.findByLabelText('Maker fee for tier 1 (bps)')) as HTMLInputElement

    await userEvent.clear(maker)
    await userEvent.type(maker, '7')
    await userEvent.click(screen.getByRole('button', { name: 'Save fee schedule' }))

    await waitFor(() =>
      expect(vi.mocked(api.PUT)).toHaveBeenCalledWith('/api/trading/admin/fees', {
        body: { tiers: [{ tier: 1, makerBps: 7, takerBps: 10 }] },
      }),
    )
  })
})
