import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import type * as accountApi from '../api/account-api'
import type { NotificationPreferences as NotificationPreferencesDto } from '@/lib/api/types'
import { renderWithProviders } from '@/test/render'

import { notificationsApi } from '../api/account-api'
import { NotificationPreferences } from './notification-preferences'

vi.mock('../api/account-api', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof accountApi
  return {
    ...actual,
    notificationsApi: {
      ...actual.notificationsApi,
      preferences: vi.fn(),
      updatePreferences: vi.fn(),
    },
  }
})

const ALL_ON: NotificationPreferencesDto = {
  items: [
    { category: 'Security', emailEnabled: true, inAppEnabled: true },
    { category: 'Account', emailEnabled: true, inAppEnabled: true },
    { category: 'Trading', emailEnabled: true, inAppEnabled: true },
    { category: 'Marketing', emailEnabled: true, inAppEnabled: true },
  ],
}

describe('NotificationPreferences', () => {
  beforeEach(() => {
    vi.mocked(notificationsApi.preferences).mockReset().mockResolvedValue(ALL_ON)
    vi.mocked(notificationsApi.updatePreferences).mockReset()
  })

  it('locks the Security row on for both channels', async () => {
    renderWithProviders(<NotificationPreferences />)

    const securityRow = (await screen.findByText('Security')).closest('tr')!
    const switches = within(securityRow).getAllByRole('switch')
    expect(switches).toHaveLength(2)
    for (const switchEl of switches) {
      expect(switchEl).toBeChecked()
      expect(switchEl).toBeDisabled()
    }
    // The lock explains itself.
    expect(within(securityRow).getByLabelText(/always on/i)).toBeInTheDocument()
  })

  it('sends the full matrix with the flipped channel and Security still on', async () => {
    vi.mocked(notificationsApi.updatePreferences).mockResolvedValue({
      items: ALL_ON.items.map((item) =>
        item.category === 'Account' ? { ...item, emailEnabled: false } : item,
      ),
    })
    const user = userEvent.setup()
    renderWithProviders(<NotificationPreferences />)

    const accountRow = (await screen.findByText('Account')).closest('tr')!
    const emailSwitch = within(accountRow).getByRole('switch', { name: /account — email/i })
    await user.click(emailSwitch)

    await vi.waitFor(() => expect(notificationsApi.updatePreferences).toHaveBeenCalledTimes(1))
    const items = vi.mocked(notificationsApi.updatePreferences).mock.calls[0]?.[0] ?? []
    const security = items.find((item) => item.category === 'Security')!
    const account = items.find((item) => item.category === 'Account')!
    expect(security).toEqual({ category: 'Security', emailEnabled: true, inAppEnabled: true })
    expect(account.emailEnabled).toBe(false)
  })

  it('renders one row per category with a switch per channel', async () => {
    renderWithProviders(<NotificationPreferences />)

    for (const category of ['Security', 'Account', 'Trading', 'Marketing']) {
      expect(await screen.findByText(category)).toBeInTheDocument()
    }
    expect(screen.getAllByRole('switch')).toHaveLength(8)
  })
})
