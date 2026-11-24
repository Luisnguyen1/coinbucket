import { screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { renderWithProviders } from '@/test/render'

import { LoginForm } from './login-form'

const state = vi.hoisted(() => ({ googleEnabled: false }))

vi.mock('../hooks/use-auth', () => ({
  useLogin: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useLoginTwoFactor: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useGoogleEnabled: () => state.googleEnabled,
}))

vi.mock('../hooks/use-rate-limit-cooldown', () => ({
  useRateLimitCooldown: () => ({ isCoolingDown: false, seconds: 0, start: vi.fn() }),
}))

describe('LoginForm Google button', () => {
  beforeEach(() => {
    state.googleEnabled = false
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
})
