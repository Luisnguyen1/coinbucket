import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { useAuthStore } from '@/features/auth/store'
import type { AppNotification } from '@/lib/api/types'
import type * as accountApi from '../api/account-api'
import { renderWithProviders } from '@/test/render'

import { notificationsApi } from '../api/account-api'
import { NotificationsBell } from './notifications-bell'

vi.mock('../api/account-api', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof accountApi
  return {
    ...actual,
    notificationsApi: {
      ...actual.notificationsApi,
      list: vi.fn(),
      unreadCount: vi.fn(),
    },
  }
})

const notifications: AppNotification[] = [
  {
    id: '1',
    type: 'Security',
    category: 'Security',
    title: 'New sign-in detected',
    body: 'A new device signed in to your account.',
    data: null,
    readAt: null,
    createdAt: '2026-11-10T12:00:00Z',
  },
  {
    id: '2',
    type: 'Account',
    category: 'Account',
    title: 'API key created',
    body: 'Key "Market bot" was created.',
    data: null,
    readAt: '2026-11-09T10:00:00Z',
    createdAt: '2026-11-09T10:00:00Z',
  },
]

describe('NotificationsBell', () => {
  beforeEach(() => {
    vi.mocked(notificationsApi.list).mockReset().mockResolvedValue({
      items: notifications,
      page: 1,
      pageSize: 10,
      totalCount: 2,
    })
    vi.mocked(notificationsApi.unreadCount).mockReset().mockResolvedValue({ count: 3 })
    useAuthStore.setState({
      status: 'authenticated',
      user: { id: 'u1', email: 'test@cb.vn', displayName: 'Test', emailConfirmed: true, twoFactorEnabled: false },
      accessToken: 'token',
      twoFactorEnabled: null,
    })
  })

  it('hides entirely when signed out', () => {
    useAuthStore.getState().clearSession()
    renderWithProviders(<NotificationsBell />)
    expect(screen.queryByRole('button', { name: /notifications/i })).not.toBeInTheDocument()
  })

  it('shows the unread count as a badge and lists the latest notifications', async () => {
    const user = userEvent.setup()
    renderWithProviders(<NotificationsBell />)

    const bell = await screen.findByRole('button', { name: 'Notifications (3 unread)' })
    expect(bell).toHaveTextContent('3')
    await user.click(bell)

    expect(await screen.findByText('New sign-in detected')).toBeInTheDocument()
    expect(screen.getByText('API key created')).toBeInTheDocument()
    expect(screen.getByText('View all')).toHaveAttribute('href', '/account/notifications')
  })

  it('does not render a badge when nothing is unread', async () => {
    vi.mocked(notificationsApi.unreadCount).mockResolvedValue({ count: 0 })
    renderWithProviders(<NotificationsBell />)

    const bell = await screen.findByRole('button', { name: /notifications/i })
    expect(bell).not.toHaveTextContent('99+')
    expect(within(bell).queryByText(/^[0-9]+$/)).not.toBeInTheDocument()
  })
})
