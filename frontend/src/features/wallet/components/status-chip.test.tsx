import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'

import { renderWithProviders } from '@/test/render'

import { DepositStatusChip, WithdrawalStatusChip, explorerTxUrl } from './status-chip'

describe('wallet status chips render', () => {
  it('renders every deposit status with its own label', async () => {
    const { unmount } = renderWithProviders(
      <div>
        <DepositStatusChip status="Pending" />
        <DepositStatusChip status="Confirmed" />
        <DepositStatusChip status="Credited" />
      </div>,
    )
    expect(await screen.findByText('Pending')).toBeInTheDocument()
    expect(screen.getByText('Confirmed')).toBeInTheDocument()
    expect(screen.getByText('Credited')).toBeInTheDocument()
    unmount()
  })

  it('renders review-pipeline withdrawal statuses distinctly', async () => {
    const { unmount } = renderWithProviders(
      <div>
        <WithdrawalStatusChip status="PendingReview" />
        <WithdrawalStatusChip status="AwaitingSecondApproval" />
        <WithdrawalStatusChip status="Broadcasting" />
        <WithdrawalStatusChip status="Rejected" />
      </div>,
    )
    expect(await screen.findByText('Pending review')).toBeInTheDocument()
    expect(screen.getByText('Awaiting 2nd approval')).toBeInTheDocument()
    expect(screen.getByText('Broadcasting')).toBeInTheDocument()
    expect(screen.getByText('Rejected')).toBeInTheDocument()
    unmount()
  })

  it('falls back to a label for unknown wire statuses instead of crashing', async () => {
    const { unmount } = renderWithProviders(<WithdrawalStatusChip status="SomethingNew" />)
    expect(await screen.findByText('Pending review')).toBeInTheDocument()
    unmount()
  })

  it('builds explorer urls for seeded networks and skips unknown ones', () => {
    expect(explorerTxUrl('BTC', 'abc')).toBe('https://mempool.space/tx/abc')
    expect(explorerTxUrl('tron', 'xyz')).toBe('https://tronscan.org/#/transaction/xyz')
    expect(explorerTxUrl('SOL', 'xyz')).toBeNull()
  })
})
