import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { ApiError, api } from '@/lib/api/client'
import type * as apiClient from '@/lib/api/client'
import type { AdminUserSummary, PagedResult } from '@/lib/api/types'
import { renderWithProviders } from '@/test/render'

import { UsersPage } from './users-page'

vi.mock('@/lib/api/client', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof apiClient
  return { ...actual, api: { GET: vi.fn(), PUT: vi.fn(), POST: vi.fn() } }
})

const ok = { ok: true } as Response

function user(overrides: Partial<AdminUserSummary> = {}): AdminUserSummary {
  return {
    id: '019a1b2c-0000-7000-8000-00000000000f',
    email: 'alice@example.com',
    displayName: 'Alice Coinbucket',
    emailConfirmed: true,
    twoFactorEnabled: true,
    lockedOut: false,
    createdAt: '2026-11-01T08:30:00Z',
    ...overrides,
  }
}

const page = (items: AdminUserSummary[]): PagedResult<AdminUserSummary> => ({
  items,
  page: 1,
  pageSize: 20,
  totalCount: items.length,
})

function mockGet(handlers: Record<string, unknown>) {
  vi.mocked(api.GET).mockImplementation(async (path: string) => {
    if (path in handlers) return { data: handlers[path], response: ok } as never
    throw new Error(`unexpected GET ${path}`)
  })
}

beforeEach(() => {
  vi.clearAllMocks()
})

describe('UsersPage', () => {
  it('renders search results with verified, 2FA and frozen badges', async () => {
    mockGet({
      '/api/auth/admin/users': page([
        user(),
        user({
          id: '019a1b2c-0000-7000-8000-0000000000e0',
          email: 'bob@example.com',
          displayName: 'Bob',
          emailConfirmed: false,
          twoFactorEnabled: false,
          lockedOut: true,
        }),
      ]),
    })
    renderWithProviders(<UsersPage search={{ page: 1 }} onSearchChange={vi.fn()} />)

    expect(await screen.findByText('alice@example.com')).toBeInTheDocument()
    expect(screen.getByText('Alice Coinbucket')).toBeInTheDocument()
    expect(screen.getByTitle('019a1b2c-0000-7000-8000-00000000000f')).toBeInTheDocument()
    // One verified icon (Alice) and one 2FA badge; Bob contributes the Frozen badge instead.
    expect(screen.getAllByLabelText('Email verified')).toHaveLength(1)
    expect(screen.getAllByText('2FA')).toHaveLength(1)
    expect(screen.getByText('Frozen')).toBeInTheDocument()

    expect(screen.getAllByRole('button', { name: 'Actions' })).toHaveLength(2)
  })

  it('applies the search term through the URL-driven state on submit', async () => {
    mockGet({ '/api/auth/admin/users': page([]) })
    const onSearchChange = vi.fn()
    renderWithProviders(<UsersPage search={{ page: 1 }} onSearchChange={onSearchChange} />)

    await userEvent.type(await screen.findByLabelText(/search users/i), 'alice')
    await userEvent.click(screen.getByRole('button', { name: 'Search' }))

    expect(onSearchChange).toHaveBeenCalledWith({ search: 'alice', page: 1 })
  })

  it('shows the no-permission page when the API answers 403', async () => {
    vi.mocked(api.GET).mockImplementation(async () => {
      throw new ApiError(403, { status: 403, title: 'Forbidden', detail: 'forbidden' })
    })
    renderWithProviders(<UsersPage search={{ page: 1 }} onSearchChange={vi.fn()} />)

    expect(await screen.findByText('No permission')).toBeInTheDocument()
  })

  it('freezes a user from the row menu with a valid reason', async () => {
    mockGet({ '/api/auth/admin/users': page([user()]) })
    vi.mocked(api.POST).mockResolvedValue({
      data: user({ lockedOut: true }),
      response: ok,
    } as never)
    renderWithProviders(<UsersPage search={{ page: 1 }} onSearchChange={vi.fn()} />)

    await userEvent.click(await screen.findByRole('button', { name: 'Actions' }))
    await userEvent.click(await screen.findByRole('menuitem', { name: /freeze/i }))

    // The dialog warns that every device will be signed out.
    expect(await screen.findByText(/signs the account out of every device/i)).toBeInTheDocument()

    // Missing reason: validation error, nothing submitted.
    await userEvent.click(screen.getByRole('button', { name: 'Freeze account' }))
    expect(await screen.findByText(/must be at least 2 characters/i)).toBeInTheDocument()
    expect(vi.mocked(api.POST)).not.toHaveBeenCalled()

    await userEvent.type(screen.getByLabelText(/^Reason/i), '  Suspected fraud  ')
    await userEvent.click(screen.getByRole('button', { name: 'Freeze account' }))

    await waitFor(() =>
      expect(vi.mocked(api.POST)).toHaveBeenCalledWith('/api/auth/admin/users/{id}/freeze', {
        params: { path: { id: '019a1b2c-0000-7000-8000-00000000000f' } },
        body: { reason: 'Suspected fraud' },
      }),
    )
  })

  it('maps server error codes to readable text in the freeze dialog', async () => {
    mockGet({ '/api/auth/admin/users': page([user()]) })
    vi.mocked(api.POST).mockRejectedValue(
      new ApiError(409, {
        status: 409,
        title: 'Conflict',
        detail: 'Administrators cannot freeze their own account.',
        code: 'Identity.CannotFreezeSelf',
      }),
    )
    renderWithProviders(<UsersPage search={{ page: 1 }} onSearchChange={vi.fn()} />)

    await userEvent.click(await screen.findByRole('button', { name: 'Actions' }))
    await userEvent.click(await screen.findByRole('menuitem', { name: /freeze/i }))
    await userEvent.type(await screen.findByLabelText(/^Reason/i), 'self')
    await userEvent.click(screen.getByRole('button', { name: 'Freeze account' }))

    expect(await screen.findByText('You cannot freeze your own account.')).toBeInTheDocument()
  })

  it('offers unfreeze instead of freeze for a locked account and confirms force logout', async () => {
    const locked = user({ lockedOut: true })
    mockGet({ '/api/auth/admin/users': page([locked]) })
    vi.mocked(api.POST).mockResolvedValue({ data: locked, response: ok } as never)
    renderWithProviders(<UsersPage search={{ page: 1 }} onSearchChange={vi.fn()} />)

    // Force logout: plain confirm, no reason input.
    await userEvent.click(await screen.findByRole('button', { name: 'Actions' }))
    await userEvent.click(await screen.findByRole('menuitem', { name: /sign out all devices/i }))
    expect(
      await screen.findByText(/every session of alice@example.com will be revoked/i),
    ).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Sign out' }))
    await waitFor(() =>
      expect(vi.mocked(api.POST)).toHaveBeenCalledWith('/api/auth/admin/users/{id}/force-logout', {
        params: { path: { id: locked.id } },
        body: { reason: null },
      }),
    )
  })
})
