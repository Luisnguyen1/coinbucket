import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'

import { renderWithProviders } from '@/test/render'

import { AdminShell } from './admin-shell'

describe('AdminShell', () => {
  it('lists only the live consoles and leaves out the KYC pages', async () => {
    renderWithProviders(<AdminShell />)

    expect(await screen.findByRole('link', { name: 'Users' })).toHaveAttribute('href', '/admin/users')
    expect(screen.getByRole('link', { name: 'Audit' })).toHaveAttribute('href', '/admin/audit')
    expect(screen.queryByRole('link', { name: 'KYC' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Limits' })).not.toBeInTheDocument()
  })
})
