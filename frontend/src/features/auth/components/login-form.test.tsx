import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { renderWithProviders } from '@/test/render'

import { LoginForm } from './login-form'

const state = vi.hoisted(() => ({
  googleEnabled: false,
  loginResult: null as unknown,
  complete: vi.fn(),
}))

vi.mock('../hooks/use-auth', () => ({
  useLogin: () => ({ mutateAsync: vi.fn(async () => state.loginResult), isPending: false }),
  useCompleteTwoFactorLogin: () => ({ mutateAsync: state.complete, isPending: false }),
  useGoogleEnabled: () => state.googleEnabled,
}))

vi.mock('../hooks/use-rate-limit-cooldown', () => ({
  useRateLimitCooldown: () => ({ isCoolingDown: false, seconds: 0, start: vi.fn() }),
}))

const challenge = {
  requiresTwoFactor: true,
  accessToken: null,
  expiresAt: null,
  user: null,
  twoFactorRequired: true,
  ticket: 'token',
  challenge: {
    challengeToken: 'token',
    expiresAt: new Date(Date.now() + 5 * 60_000).toISOString(),
    methods: ['totp', 'recovery_code'],
  },
}

const session = {
  accessToken: 'access-token',
  expiresAt: new Date(Date.now() + 300_000).toISOString(),
  user: {
    id: 'u',
    email: 'user@example.com',
    displayName: 'A',
    emailConfirmed: true,
    twoFactorEnabled: true,
  },
  recoveryCodesLeft: null,
}

async function signIn(user: ReturnType<typeof userEvent.setup>) {
  await user.type(await screen.findByLabelText('Email'), 'user@example.com')
  await user.type(screen.getByLabelText('Password'), 'pw')
  await user.click(screen.getByRole('button', { name: 'Log in' }))
}

describe('LoginForm', () => {
  beforeEach(() => {
    state.googleEnabled = false
    state.loginResult = null
    state.complete.mockReset()
    state.complete.mockResolvedValue(session)
  })

  it('hides the provider button when the backend has no Google provider', async () => {
    renderWithProviders(<LoginForm />)

    expect(await screen.findByLabelText('Email')).toBeInTheDocument()
    expect(screen.queryByTestId('google-login')).not.toBeInTheDocument()
  })

  it('shows the provider button and keeps the redirect target', async () => {
    state.googleEnabled = true
    renderWithProviders(<LoginForm redirectTo="/settings/profile" />)

    expect(await screen.findByTestId('google-login')).toHaveAttribute(
      'href',
      '/api/auth/external/google?mode=login&returnUrl=%2Fsettings%2Fprofile',
    )
  })

  it('shows the second-factor step for a 2FA challenge with a countdown', async () => {
    state.loginResult = challenge
    const user = userEvent.setup()
    renderWithProviders(<LoginForm />)

    await signIn(user)

    expect(await screen.findByText(/expires in/i)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /use a recovery code/i })).toBeInTheDocument()
    expect(screen.getByLabelText('Authentication code')).toBeInTheDocument()
  })

  it('exchanges a recovery code for a session with the challenge token', async () => {
    state.loginResult = challenge
    const user = userEvent.setup()
    renderWithProviders(<LoginForm />)

    await signIn(user)
    await user.click(await screen.findByRole('button', { name: /use a recovery code/i }))
    await user.type(await screen.findByLabelText('Recovery code'), 'ABCD-EFGH')
    await user.click(screen.getByRole('button', { name: 'Verify' }))

    expect(state.complete).toHaveBeenCalledWith({
      challengeToken: 'token',
      ticket: null,
      code: null,
      recoveryCode: 'ABCD-EFGH',
    })
  })
})
