import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { ApiError } from '@/lib/api/client'
import { renderWithProviders } from '@/test/render'

import { LinkedAccounts } from './linked-accounts'

const state = vi.hoisted(() => ({
  googleEnabled: true,
  logins: [] as { provider: string; displayName: string }[],
  isLoading: false,
  createTicket: vi.fn(),
  removeLogin: vi.fn(),
}))

vi.mock('@/features/auth/hooks/use-auth', () => ({
  useGoogleEnabled: () => state.googleEnabled,
}))

const redirectTo = vi.hoisted(() => vi.fn())

vi.mock('@/lib/navigation', () => ({ redirectTo }))

vi.mock('../hooks/use-account', () => ({
  useExternalLogins: () => ({
    data: state.isLoading ? undefined : state.logins,
    isLoading: state.isLoading,
    isError: false,
    error: null,
  }),
  useCreateExternalLinkTicket: () => ({ mutateAsync: state.createTicket, isPending: false }),
  useRemoveExternalLogin: () => ({ mutateAsync: state.removeLogin, isPending: false }),
}))

describe('LinkedAccounts', () => {
  beforeEach(() => {
    redirectTo.mockReset()
    state.googleEnabled = true
    state.logins = []
    state.isLoading = false
    state.createTicket.mockReset()
    state.removeLogin.mockReset()
  })

  it('shows an empty state and hides linking when the provider is off', async () => {
    state.googleEnabled = false
    renderWithProviders(<LinkedAccounts />)

    expect(await screen.findByText('No linked accounts.')).toBeInTheDocument()
    expect(screen.queryByTestId('link-google')).not.toBeInTheDocument()
  })

  it('starts the link flow with a fresh ticket', async () => {
    state.createTicket.mockResolvedValue({ ticket: 'ticket-1', expiresAt: '2026-01-01T00:02:00Z' })
    renderWithProviders(<LinkedAccounts />)

    await userEvent.click(await screen.findByTestId('link-google'))

    expect(state.createTicket).toHaveBeenCalled()
    expect(redirectTo).toHaveBeenCalledWith(
      '/api/auth/external/google?mode=link&returnUrl=%2Fsettings%2Fprofile&ticket=ticket-1',
    )
  })

  it('unlinks Google after confirmation', async () => {
    state.logins = [{ provider: 'Google', displayName: 'Google' }]
    state.removeLogin.mockResolvedValue(undefined)
    renderWithProviders(<LinkedAccounts />)

    await userEvent.click(await screen.findByRole('button', { name: 'Unlink' }))
    await userEvent.click(screen.getByRole('button', { name: 'Unlink Google' }))

    expect(state.removeLogin).toHaveBeenCalled()
    expect(await screen.findByText('Google sign-in was removed.')).toBeInTheDocument()
  })

  it('explains why the last sign-in method cannot be removed', async () => {
    state.logins = [{ provider: 'Google', displayName: 'Google' }]
    state.removeLogin.mockRejectedValue(
      new ApiError(409, {
        title: 'Set a password or link another sign-in method before removing this one.',
        status: 409,
        code: 'Identity.CannotRemoveLastLoginMethod',
      }),
    )
    renderWithProviders(<LinkedAccounts />)

    await userEvent.click(await screen.findByRole('button', { name: 'Unlink' }))
    await userEvent.click(screen.getByRole('button', { name: 'Unlink Google' }))

    expect(await screen.findByText(/before removing this one/i)).toBeInTheDocument()
    expect(screen.queryByText('Google sign-in was removed.')).not.toBeInTheDocument()
  })
})
