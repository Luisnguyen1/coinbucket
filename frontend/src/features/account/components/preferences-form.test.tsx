import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { vi } from 'vitest'

import { ApiError } from '@/lib/api/client'
import type { Profile } from '@/lib/api/types'
import { renderWithProviders } from '@/test/render'

import { PreferencesForm } from './preferences-form'

const updatePreferences = vi.fn()

vi.mock('../hooks/use-account', () => ({
  useUpdatePreferences: () => ({ mutateAsync: updatePreferences, isPending: false }),
}))

const profile: Profile = {
  id: '01a1c60c-220e-7c76-9ab3-c93665c2287e',
  email: 'alice@example.com',
  displayName: 'Alice',
  emailVerified: true,
  createdAt: '2026-01-01T00:00:00Z',
  preferences: { currency: 'VND', theme: 'dark', timeZone: 'Asia/Ho_Chi_Minh' },
}

describe('PreferencesForm', () => {
  it('saves the preferences loaded from the profile', async () => {
    updatePreferences.mockResolvedValue(profile.preferences)
    renderWithProviders(<PreferencesForm profile={profile} />)

    await userEvent.click(await screen.findByRole('button', { name: 'Save preferences' }))

    expect(updatePreferences).toHaveBeenCalledWith({
      currency: 'VND',
      theme: 'dark',
      timeZone: 'Asia/Ho_Chi_Minh',
    })
    expect(await screen.findByText('Preferences saved.')).toBeInTheDocument()
  })

  it('shows field errors returned by the API', async () => {
    updatePreferences.mockRejectedValue(
      new ApiError(400, {
        title: 'One or more validation errors occurred.',
        status: 400,
        errors: { timeZone: ['Time zone must be a valid IANA time zone.'] },
      }),
    )
    renderWithProviders(<PreferencesForm profile={profile} />)

    await userEvent.click(await screen.findByRole('button', { name: 'Save preferences' }))

    expect(await screen.findByText(/valid IANA time zone/i)).toBeInTheDocument()
  })

  it('shows the current time zone in the combobox trigger', async () => {
    renderWithProviders(<PreferencesForm profile={profile} />)

    expect(await screen.findByRole('combobox', { name: 'Time zone' })).toHaveTextContent(
      'Asia/Ho_Chi_Minh',
    )
  })
})
