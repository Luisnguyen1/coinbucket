import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'

import { ApiError } from '@/lib/api/client'
import { renderWithProviders } from '@/test/render'

import { RegisterForm } from './register-form'

const registerUser = vi.fn()

vi.mock('../hooks/use-auth', () => ({
  useRegister: () => ({ mutateAsync: registerUser, isPending: false }),
  useGoogleEnabled: () => false,
}))

async function submit() {
  const user = userEvent.setup()
  await user.type(await screen.findByLabelText('Display name'), 'Alice')
  await user.type(await screen.findByLabelText('Email'), 'alice@example.com')
  await user.type(await screen.findByLabelText('Password'), 'Sup3rSecret!')
  await user.type(await screen.findByLabelText('Confirm password'), 'Sup3rSecret!')
  await user.click(screen.getByRole('button', { name: 'Create account' }))
}

describe('RegisterForm', () => {
  it('shows the check-email screen for the shared 202 response', async () => {
    registerUser.mockResolvedValue({ message: 'Check your inbox to continue.' })
    renderWithProviders(<RegisterForm />)

    await submit()

    expect(await screen.findByText(/check your email/i)).toBeInTheDocument()
    expect(screen.getByText('alice@example.com')).toBeInTheDocument()
  })

  it('shows the wait time from a 429 and locks the submit button', async () => {
    registerUser.mockRejectedValue(
      new ApiError(
        429,
        { title: 'Too many requests', status: 429, code: 'Identity.TooManyRequests' },
        30,
      ),
    )
    renderWithProviders(<RegisterForm />)

    await submit()

    expect(await screen.findByText(/try again in 30 seconds/i)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /try again in 30s/i })).toBeDisabled()
  })
})
