import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'

import { ApiError } from '@/lib/api/client'
import { renderWithProviders } from '@/test/render'

import { ResetPasswordForm } from './reset-password-form'
import { useAuthStore } from '../store'

const resetPassword = vi.fn()

vi.mock('../hooks/use-auth', () => ({
  useResetPassword: () => ({ mutateAsync: resetPassword, isPending: false }),
}))

const uid = '11111111-1111-4111-8111-111111111111'
const token = 'a-token'

describe('ResetPasswordForm', () => {
  it('sends the new password and returns to the login page', async () => {
    resetPassword.mockResolvedValue(undefined)
    const { router } = renderWithProviders(<ResetPasswordForm uid={uid} token={token} />)

    await userEvent.type(await screen.findByLabelText('New password'), 'Sup3rSecret!')
    await userEvent.type(await screen.findByLabelText('Confirm new password'), 'Sup3rSecret!')
    await userEvent.click(screen.getByRole('button', { name: /set new password/i }))

    expect(resetPassword).toHaveBeenCalledWith({
      userId: uid,
      token,
      newPassword: 'Sup3rSecret!',
    })
    expect(router.state.location.pathname).toBe('/login')
    expect(router.state.location.search).toEqual({ reset: 1 })
  })

  it('offers a new link when the token is expired or already used', async () => {
    resetPassword.mockRejectedValue(
      new ApiError(400, { title: 'Invalid', status: 400, code: 'Identity.InvalidResetToken' }),
    )
    renderWithProviders(<ResetPasswordForm uid={uid} token={token} />)

    await userEvent.type(await screen.findByLabelText('New password'), 'Sup3rSecret!')
    await userEvent.type(await screen.findByLabelText('Confirm new password'), 'Sup3rSecret!')
    await userEvent.click(screen.getByRole('button', { name: /set new password/i }))

    expect(await screen.findByText(/expired or has already been used/i)).toBeInTheDocument()
    expect(screen.getByRole('link', { name: /request a new link/i })).toHaveAttribute(
      'href',
      '/forgot-password',
    )
  })

  it('enforces the backend password policy on the client', async () => {
    renderWithProviders(<ResetPasswordForm uid={uid} token={token} />)

    await userEvent.type(await screen.findByLabelText('New password'), 'weakpass')
    await userEvent.type(await screen.findByLabelText('Confirm new password'), 'weakpass')
    await userEvent.click(screen.getByRole('button', { name: /set new password/i }))

    expect(await screen.findByText(/must contain a digit/i)).toBeInTheDocument()
    expect(resetPassword).not.toHaveBeenCalled()
  })

  it('requires the confirmation to match', async () => {
    renderWithProviders(<ResetPasswordForm uid={uid} token={token} />)

    await userEvent.type(await screen.findByLabelText('New password'), 'Sup3rSecret!')
    await userEvent.type(await screen.findByLabelText('Confirm new password'), 'Sup3rSecret2')
    await userEvent.click(screen.getByRole('button', { name: /set new password/i }))

    expect(await screen.findByText(/passwords do not match/i)).toBeInTheDocument()
    expect(resetPassword).not.toHaveBeenCalled()
  })

  it('drops the current session when the reset succeeds', async () => {
    resetPassword.mockResolvedValue(undefined)
    useAuthStore.getState().setSession({
      accessToken: 'token',
      expiresAt: new Date().toISOString(),
      user: {
        id: uid,
        email: 'alice@example.com',
        displayName: 'Alice',
        emailVerified: true,
        preferences: { currency: 'USD', theme: 'system', timeZone: 'UTC' },
      },
    })

    renderWithProviders(<ResetPasswordForm uid={uid} token={token} />)

    await userEvent.type(await screen.findByLabelText('New password'), 'Sup3rSecret!')
    await userEvent.type(await screen.findByLabelText('Confirm new password'), 'Sup3rSecret!')
    await userEvent.click(screen.getByRole('button', { name: /set new password/i }))

    await vi.waitFor(() => expect(useAuthStore.getState().status).toBe('anonymous'))
  })
})
