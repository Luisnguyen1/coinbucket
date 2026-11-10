import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'

import { ApiError } from '@/lib/api/client'
import { renderWithProviders } from '@/test/render'

import { ForgotPasswordForm } from './forgot-password-form'

const forgotPassword = vi.fn().mockResolvedValue(undefined)

vi.mock('../hooks/use-auth', () => ({
  useForgotPassword: () => ({ mutateAsync: forgotPassword, isPending: false }),
}))

describe('ForgotPasswordForm', () => {
  it('shows the same neutral message for any email', async () => {
    renderWithProviders(<ForgotPasswordForm />)

    await userEvent.type(await screen.findByLabelText('Email'), 'alice@example.com')
    await userEvent.click(screen.getByRole('button', { name: /send reset link/i }))

    expect(forgotPassword).toHaveBeenCalledWith({ email: 'alice@example.com' })
    expect(
      await screen.findByText(/if the email exists, you will receive a reset link/i),
    ).toBeInTheDocument()
  })

  it('rejects a malformed email before calling the API', async () => {
    renderWithProviders(<ForgotPasswordForm />)

    await userEvent.type(await screen.findByLabelText('Email'), 'not-an-email')
    await userEvent.click(screen.getByRole('button', { name: /send reset link/i }))

    expect(await screen.findByText(/enter a valid email/i)).toBeInTheDocument()
    expect(forgotPassword).not.toHaveBeenCalled()
  })

  it('shows the wait time from a 429 and locks the submit button', async () => {
    forgotPassword.mockRejectedValueOnce(
      new ApiError(
        429,
        { title: 'Too many requests', status: 429, code: 'Identity.TooManyRequests' },
        45,
      ),
    )
    renderWithProviders(<ForgotPasswordForm />)

    await userEvent.type(await screen.findByLabelText('Email'), 'alice@example.com')
    await userEvent.click(screen.getByRole('button', { name: /send reset link/i }))

    expect(await screen.findByText(/try again in 45 seconds/i)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /try again in 45s/i })).toBeDisabled()
  })
})
