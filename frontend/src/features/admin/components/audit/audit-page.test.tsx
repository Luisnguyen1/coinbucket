import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'

import { ApiError, api } from '@/lib/api/client'
import type * as apiClient from '@/lib/api/client'
import type { PagedResult } from '@/lib/api/types'
import { renderWithProviders } from '@/test/render'

import { AuditPage } from './audit-page'

vi.mock('@/lib/api/client', async (importOriginal) => {
  const actual = (await importOriginal()) as typeof apiClient
  return { ...actual, api: { GET: vi.fn(), PUT: vi.fn(), POST: vi.fn() } }
})

const ok = { ok: true } as Response

function entry(
  overrides: Partial<{ id: string; action: string; actorUserId: string | null; hash: string }> = {},
) {
  return {
    id: '019a1b2c-0000-7000-8000-000000000001',
    occurredAt: '2026-11-01T08:30:00Z',
    actorType: 'Admin',
    actorUserId: '019a1b2c-0000-7000-8000-00000000aaaa',
    action: 'Kyc.LimitsUpdated',
    subjectType: 'KycLimits',
    subjectId: null,
    ipAddress: '203.0.113.10',
    userAgent: null,
    beforeJson: null,
    afterJson: null,
    previousHash: '0000',
    hash: 'aabbccddeeff0011223344556677',
    ...overrides,
  }
}

const entries: PagedResult<ReturnType<typeof entry>> = {
  items: [entry()],
  page: 1,
  pageSize: 25,
  totalCount: 1,
}

const validChain = {
  isValid: true,
  headHash: '99887766554433221100',
  entryCount: 42,
  firstBrokenEntryId: null,
  expectedHash: null,
  actualHash: null,
}

function mockGet(handlers: Record<string, unknown>) {
  vi.mocked(api.GET).mockImplementation(async (path: string) => {
    if (path in handlers) return { data: handlers[path], response: ok } as never
    throw new Error(`unexpected GET ${path}`)
  })
}

beforeEach(() => {
  vi.clearAllMocks()
})

describe('AuditPage', () => {
  it('renders results, the valid chain banner and export control', async () => {
    mockGet({ '/api/audit': entries, '/api/audit/verify': validChain })
    const onSearchChange = vi.fn()
    renderWithProviders(<AuditPage search={{ page: 1 }} onSearchChange={onSearchChange} />)

    expect(await screen.findByText('Kyc.LimitsUpdated')).toBeInTheDocument()
    expect(screen.getByText('Admin')).toBeInTheDocument()
    expect(screen.getByText('203.0.113.10')).toBeInTheDocument()
    // Chain banner: valid state with entry count and head-hash prefix.
    expect(screen.getByText('Audit chain valid')).toBeInTheDocument()
    expect(screen.getByText('42 entries')).toBeInTheDocument()
    expect(screen.getByTitle('99887766554433221100')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: /export csv/i })).toBeEnabled()
  })

  it('raises a destructive banner naming the first broken entry when the chain is invalid', async () => {
    mockGet({
      '/api/audit': { ...entries, items: [] },
      '/api/audit/verify': {
        isValid: false,
        headHash: null,
        entryCount: 42,
        firstBrokenEntryId: '019a1b2c-0000-7000-8000-00000000000f',
        expectedHash: 'aaaa',
        actualHash: 'bbbb',
      },
    })
    renderWithProviders(<AuditPage search={{ page: 1 }} onSearchChange={vi.fn()} />)

    const alert = await screen.findByRole('alert')
    expect(alert).toHaveTextContent('Audit chain INVALID')
    expect(alert).toHaveTextContent('019a1b2c')
    // No rows: empty state, not a fake table.
    expect(screen.getByText('No entries match these filters.')).toBeInTheDocument()
  })

  it('shows the no-permission page when the API answers 403', async () => {
    vi.mocked(api.GET).mockImplementation(async () => {
      throw new ApiError(403, { status: 403, title: 'Forbidden', detail: 'forbidden' })
    })
    renderWithProviders(<AuditPage search={{ page: 1 }} onSearchChange={vi.fn()} />)

    expect(await screen.findByText('No permission')).toBeInTheDocument()
    expect(screen.getByText(/does not have admin access to this area/i)).toBeInTheDocument()
  })

  it('applies filters through the URL-driven search state', async () => {
    mockGet({ '/api/audit': entries, '/api/audit/verify': validChain })
    const onSearchChange = vi.fn()
    renderWithProviders(<AuditPage search={{ page: 1 }} onSearchChange={onSearchChange} />)

    await userEvent.type(await screen.findByLabelText(/action \(prefix\)/i), 'Kyc.')
    await userEvent.click(screen.getByRole('button', { name: 'Apply' }))

    expect(onSearchChange).toHaveBeenCalledWith({ action: 'Kyc.', page: 1 })
  })
})
