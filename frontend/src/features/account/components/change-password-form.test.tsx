import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { vi } from 'vitest'

import { ApiError } from '@/lib/api/client'
import { renderWithProviders } from '@/test/render'

import { ChangePasswordForm } from './change-password-form'

const changePassword = vi.fn()

vi.mock('../hooks/use-account', () => ({
  useChangePassword: () => ({ mutateAsync: changePassword, isPending: false }),
}))

async function fill(current = 'Sup3rSecret!', next = 'N3wSecret!pass') {
  const user = userEvent.setup()
  await user.type(await screen.findByLabelText('Current password'), current)
  await user.type(screen.getByLabelText('New password'), next)
  await user.type(screen.getByLabelText('Confirm new password'), next)
  await user.click(screen.getByRole('button', { name: 'Change password' }))
}

describe('ChangePasswordForm', () => {
  it('tells the user the other devices were signed out', async () => {
    changePassword.mockResolvedValue({
      accessToken: 'token',
      expiresAt: '2026-01-01T00:10:00Z',
      user: {
        id: '01a1c60c-220e-7c76-9ab3-c93665c2287e',
        email: 'alice@example.com',
        displayName: 'Alice',
        emailVerified: true,
        preferences: { currency: 'USD', theme: 'system', timeZone: 'UTC' },
      },
    })
    renderWithProviders(<ChangePasswordForm />)

    await fill()

    expect(changePassword).toHaveBeenCalledWith({
      currentPassword: 'Sup3rSecret!',
      newPassword: 'N3wSecret!pass',
    })
    expect(await screen.findByText(/all other devices have been signed out/i)).toBeInTheDocument()
  })

  it('reports a wrong current password on that field', async () => {
    changePassword.mockRejectedValue(
      new ApiError(400, {
        title: 'The current password is incorrect.',
        status: 400,
        code: 'Identity.InvalidPassword',
      }),
    )
    renderWithProviders(<ChangePasswordForm />)

    await fill()

    expect(await screen.findByText(/current password is incorrect/i)).toBeInTheDocument()
    expect(screen.queryByText(/other devices/i)).not.toBeInTheDocument()
  })

  it('rejects mismatched passwords before calling the API', async () => {
    renderWithProviders(<ChangePasswordForm />)

    await userEvent.type(await screen.findByLabelText('Current password'), 'Sup3rSecret!')
    await userEvent.type(screen.getByLabelText('New password'), 'N3wSecret!pass')
    await userEvent.type(screen.getByLabelText('Confirm new password'), 'Different!pass9')
    await userEvent.click(screen.getByRole('button', { name: 'Change password' }))

    expect(await screen.findByText(/passwords do not match/i)).toBeInTheDocument()
    expect(changePassword).not.toHaveBeenCalled()
  })
})
