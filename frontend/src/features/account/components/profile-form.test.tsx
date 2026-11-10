import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { vi } from 'vitest'

import { ApiError } from '@/lib/api/client'
import type { Profile } from '@/lib/api/types'
import { renderWithProviders } from '@/test/render'

import { ProfileForm } from './profile-form'

const updateProfile = vi.fn()

vi.mock('../hooks/use-account', () => ({
  useUpdateProfile: () => ({ mutateAsync: updateProfile, isPending: false }),
}))

const profile: Profile = {
  id: '01a1c60c-220e-7c76-9ab3-c93665c2287e',
  email: 'alice@example.com',
  displayName: 'Alice',
  emailVerified: true,
  createdAt: '2026-01-01T00:00:00Z',
  preferences: { currency: 'USD', theme: 'system', timeZone: 'UTC' },
}

describe('ProfileForm', () => {
  it('shows the current name and saves a new one', async () => {
    updateProfile.mockResolvedValue({ ...profile, displayName: 'Alice Cooper' })
    renderWithProviders(<ProfileForm profile={profile} />)

    const input = await screen.findByLabelText('Display name')
    expect(input).toHaveValue('Alice')

    await userEvent.clear(input)
    await userEvent.type(input, 'Alice Cooper')
    await userEvent.click(screen.getByRole('button', { name: 'Save profile' }))

    expect(updateProfile).toHaveBeenCalledWith({ displayName: 'Alice Cooper' })
    expect(await screen.findByText('Profile updated.')).toBeInTheDocument()
  })

  it('rejects a blank display name before calling the API', async () => {
    renderWithProviders(<ProfileForm profile={profile} />)

    await userEvent.clear(await screen.findByLabelText('Display name'))
    await userEvent.type(screen.getByLabelText('Display name'), '   ')
    await userEvent.click(screen.getByRole('button', { name: 'Save profile' }))

    expect(await screen.findByText(/display name is required/i)).toBeInTheDocument()
    expect(updateProfile).not.toHaveBeenCalled()
  })

  it('maps server field errors onto the input', async () => {
    updateProfile.mockRejectedValue(
      new ApiError(400, {
        title: 'One or more validation errors occurred.',
        status: 400,
        errors: { displayName: ['Display name must not contain control characters.'] },
      }),
    )
    renderWithProviders(<ProfileForm profile={profile} />)

    const input = await screen.findByLabelText('Display name')
    await userEvent.clear(input)
    await userEvent.type(input, 'Alice!')
    await userEvent.click(screen.getByRole('button', { name: 'Save profile' }))

    expect(await screen.findByText(/control characters/i)).toBeInTheDocument()
  })
})
