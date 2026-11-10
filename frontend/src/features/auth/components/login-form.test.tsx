import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'

import { ApiError } from '@/lib/api/client'
import { renderWithProviders } from '@/test/render'

import { LoginForm } from './login-form'

const login = vi.fn()

vi.mock('../hooks/use-auth', () => ({
  useLogin: () => ({ mutateAsync: login, isPending: false }),
}))

async function submit() {
  const user = userEvent.setup()
  await user.type(await screen.findByLabelText('Email'), 'alice@example.com')
  await user.type(await screen.findByLabelText('Password'), 'Sup3rSecret!')
  await user.click(screen.getByRole('button', { name: 'Log in' }))
}

describe('LoginForm', () => {
  it('shows the wait time from a 429 and locks the submit button', async () => {
    login.mockRejectedValue(
      new ApiError(
        429,
        { title: 'Too many requests', status: 429, code: 'Identity.TooManyRequests' },
        60,
      ),
    )
    renderWithProviders(<LoginForm />)

    await submit()

    expect(await screen.findByText(/try again in 60 seconds/i)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /try again in 60s/i })).toBeDisabled()
  })

  it('explains a temporary lockout and links to the reset form', async () => {
    login.mockRejectedValue(
      new ApiError(403, { title: 'Locked', status: 403, code: 'Identity.LockedOut' }),
    )
    renderWithProviders(<LoginForm />)

    await submit()

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent(/temporarily locked/i)
    expect(alert).toHaveTextContent(/15 minutes/i)
    expect(within(alert).getByRole('link', { name: /forgot password/i })).toHaveAttribute(
      'href',
      '/forgot-password',
    )
  })

  it('keeps field errors for invalid credentials', async () => {
    login.mockRejectedValue(
      new ApiError(401, {
        title: 'Email or password is incorrect.',
        status: 401,
        code: 'Identity.InvalidCredentials',
      }),
    )
    renderWithProviders(<LoginForm />)

    await submit()

    expect(await screen.findByRole('alert')).toHaveTextContent(/email or password is incorrect/i)
    expect(screen.getByRole('button', { name: 'Log in' })).toBeEnabled()
  })
})
