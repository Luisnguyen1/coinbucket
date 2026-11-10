import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'

import { renderWithProviders } from '@/test/render'

import { EmailVerificationBanner } from './email-verification-banner'

const resend = vi.fn().mockResolvedValue(undefined)

vi.mock('../hooks/use-auth', () => ({
  useAuth: () => ({
    user: { id: '1', email: 'alice@example.com', displayName: 'Alice', emailVerified: false },
  }),
  useResendVerification: () => ({ mutateAsync: resend, isPending: false }),
}))

describe('EmailVerificationBanner', () => {
  it('sends a new link and starts the cooldown', async () => {
    renderWithProviders(<EmailVerificationBanner />)

    expect(await screen.findByText(/confirm your email address/i)).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: /resend email/i }))

    expect(resend).toHaveBeenCalledOnce()
    expect(await screen.findByText(/check your inbox/i)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /resend in 60s/i })).toBeDisabled()
  })
})
