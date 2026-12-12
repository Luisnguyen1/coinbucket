import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import type { Session } from '@/lib/api/types'
import type * as accountApi from '../api/account-api'
import { renderWithProviders } from '@/test/render'

import { securityApi } from '../api/account-api'
import { SessionsCard } from './sessions-card'

vi.mock('../api/account-api', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof accountApi
  return {
    ...actual,
    securityApi: {
      sessions: vi.fn(),
      revokeSession: vi.fn(),
      revokeAllSessions: vi.fn(),
      loginHistory: vi.fn(),
      setAntiPhishingCode: vi.fn(),
    },
  }
})

const sessions: Session[] = [
  {
    id: '11111111-1111-1111-1111-111111111111',
    deviceName: 'MacBook Pro',
    deviceType: 'Desktop',
    ipAddress: '203.0.113.10',
    country: 'US',
    city: 'San Francisco',
    createdAt: '2026-11-01T08:00:00Z',
    lastSeenAt: '2026-11-10T09:30:00Z',
    isCurrent: true,
  },
  {
    id: '22222222-2222-2222-2222-222222222222',
    deviceName: 'iPhone 15',
    deviceType: 'Mobile',
    ipAddress: '198.51.100.7',
    country: 'VN',
    city: 'Hanoi',
    createdAt: '2026-10-20T10:00:00Z',
    lastSeenAt: '2026-11-09T18:00:00Z',
    isCurrent: false,
  },
]

describe('SessionsCard', () => {
  beforeEach(() => {
    vi.mocked(securityApi.sessions).mockReset().mockResolvedValue(sessions)
    vi.mocked(securityApi.revokeSession).mockReset().mockResolvedValue(undefined)
    vi.mocked(securityApi.revokeAllSessions).mockReset().mockResolvedValue(undefined)
  })

  it('renders every session with device, IP and the current badge', async () => {
    renderWithProviders(<SessionsCard />)

    // The card also renders a stacked phone layout (hidden on desktop), so the name
    // appears twice in jsdom; the table row is the first match.
    const currentRow = (await screen.findAllByText('MacBook Pro'))[0]!.closest('tr')!
    expect(within(currentRow).getByText('This device')).toBeInTheDocument()
    expect(within(currentRow).getByText('203.0.113.10')).toBeInTheDocument()

    const otherRow = screen.getAllByText('iPhone 15')[0]!.closest('tr')!
    expect(within(otherRow).queryByText('This device')).not.toBeInTheDocument()
    expect(within(otherRow).getByText('198.51.100.7')).toBeInTheDocument()
  })

  it('revokes one non-current session through the API', async () => {
    const user = userEvent.setup()
    renderWithProviders(<SessionsCard />)

    const otherRow = (await screen.findAllByText('iPhone 15'))[0]!.closest('tr')!
    await user.click(within(otherRow).getByRole('button', { name: /sign out iPhone 15/i }))

    await vi.waitFor(() =>
      expect(securityApi.revokeSession).toHaveBeenCalledWith(
        '22222222-2222-2222-2222-222222222222',
      ),
    )
  })

  it('confirms before revoking every session', async () => {
    const user = userEvent.setup()
    renderWithProviders(<SessionsCard />)

    await user.click(await screen.findByRole('button', { name: /sign out all devices/i }))
    const dialog = await screen.findByRole('alertdialog')
    expect(within(dialog).getByText('Sign out all devices?')).toBeInTheDocument()

    await user.click(within(dialog).getByRole('button', { name: /sign out all devices/i }))
    await vi.waitFor(() => expect(securityApi.revokeAllSessions).toHaveBeenCalledWith(true))
  })

  it('shows an empty state when there are no sessions', async () => {
    vi.mocked(securityApi.sessions).mockResolvedValue([])
    renderWithProviders(<SessionsCard />)

    expect(await screen.findByText('No active sessions.')).toBeInTheDocument()
  })
})
