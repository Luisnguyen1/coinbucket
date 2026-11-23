import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'

import { ApiError } from '@/lib/api/client'
import { renderWithProviders } from '@/test/render'

import { AdminErrorState } from './admin-states'

describe('AdminErrorState', () => {
  it('renders the full no-permission page for a 403', async () => {
    renderWithProviders(
      <AdminErrorState error={new ApiError(403, { status: 403, title: 'Forbidden' })} />,
    )

    expect(await screen.findByText('No permission')).toBeInTheDocument()
    // Contact line tells the operator who to reach.
    expect(screen.getByText(/contact your CoinBucket system administrator/i)).toBeInTheDocument()
    expect(await screen.findByRole('link', { name: 'Back to app' })).toHaveAttribute('href', '/')
  })

  it('names the failure and offers retry for non-403 errors', async () => {
    const onRetry = vi.fn()
    renderWithProviders(
      <AdminErrorState
        error={new ApiError(500, { status: 500, title: 'Internal Server Error' })}
        onRetry={onRetry}
      />,
    )

    expect(
      await screen.findByText(/could not load data: internal server error/i),
    ).toBeInTheDocument()
    await userEvent.click(await screen.findByRole('button', { name: 'Retry' }))
    expect(onRetry).toHaveBeenCalledOnce()
  })
})
