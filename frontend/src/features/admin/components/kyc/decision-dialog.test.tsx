import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { ApiError, api } from '@/lib/api/client'
import type * as apiClient from '@/lib/api/client'
import type { KycReview } from '@/lib/api/types'
import { renderWithProviders } from '@/test/render'

import { DecisionDialog } from './decision-dialog'

vi.mock('@/lib/api/client', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof apiClient
  return { ...actual, api: { GET: vi.fn(), PUT: vi.fn(), POST: vi.fn() } }
})

const ok = { ok: true } as Response

const review: KycReview = {
  id: '019a1b2c-0000-7000-8000-000000000010',
  userId: '019a1b2c-0000-7000-8000-00000000user',
  tier: 2,
  status: 'open',
  providerNote: 'escalated by provider',
  createdAt: '2026-11-01T09:00:00Z',
  decidedAt: null,
  decidedBy: null,
  decisionNote: null,
}

function renderDialog(onOpenChange = vi.fn()) {
  renderWithProviders(<DecisionDialog review={review} open onOpenChange={onOpenChange} />)
  return onOpenChange
}

beforeEach(() => {
  vi.clearAllMocks()
})

describe('DecisionDialog', () => {
  it('requires a minimum-length reason when rejecting', async () => {
    renderDialog()
    await userEvent.click(await screen.findByRole('button', { name: 'Reject' }))

    // Missing reason.
    await userEvent.click(screen.getByRole('button', { name: 'Record decision' }))
    expect(await screen.findByText('A reason is required to reject.')).toBeInTheDocument()

    // Too short.
    await userEvent.type(screen.getByLabelText(/^Reason/i), 'no')
    await userEvent.click(screen.getByRole('button', { name: 'Record decision' }))
    expect(await screen.findByText('Reason must be at least 10 characters.')).toBeInTheDocument()

    expect(vi.mocked(api.POST)).not.toHaveBeenCalled()
  })

  it('submits a valid rejection with the trimmed reason', async () => {
    vi.mocked(api.POST).mockResolvedValue({ data: undefined, response: ok } as never)
    const onOpenChange = renderDialog()

    await userEvent.click(await screen.findByRole('button', { name: 'Reject' }))
    await userEvent.type(screen.getByLabelText(/^Reason/i), '  Documents unreadable.  ')
    await userEvent.click(screen.getByRole('button', { name: 'Record decision' }))

    await waitFor(() =>
      expect(vi.mocked(api.POST)).toHaveBeenCalledWith(
        '/api/kyc/admin/reviews/{reviewId}/decision',
        {
          params: { path: { reviewId: review.id } },
          body: { decision: 'reject', reason: 'Documents unreadable.' },
        },
      ),
    )
    await waitFor(() => expect(onOpenChange).toHaveBeenCalledWith(false))
  })

  it('shows the separation-of-duties error instead of raw problem details', async () => {
    vi.mocked(api.POST).mockRejectedValue(
      new ApiError(403, {
        status: 403,
        title: 'Forbidden',
        detail: 'The reviewer must differ from the applicant.',
        code: 'Kyc.CannotReviewOwnApplication',
      }),
    )
    renderDialog()

    await userEvent.click(await screen.findByRole('button', { name: 'Record decision' }))

    expect(await screen.findByText('You cannot decide your own application.')).toBeInTheDocument()
  })
})
