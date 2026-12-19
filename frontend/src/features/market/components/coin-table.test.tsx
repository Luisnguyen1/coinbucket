import { screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'

import type { CoinSummary } from '@/lib/api/types'
import { renderWithProviders } from '@/test/render'

import { CoinTable } from './coin-table'

const coins: CoinSummary[] = [
  {
    id: '1',
    slug: 'bitcoin',
    symbol: 'btc',
    name: 'Bitcoin',
    imageUrl: null,
    rank: 1,
    price: 67123.45,
    change24hPct: 2.5,
    marketCap: 1_320_000_000_000,
    volume24h: 35_000_000_000,
    circulatingSupply: 19_700_000,
    lastUpdatedAt: '2026-10-10T00:00:00Z',
    currency: 'USD',
  },
  {
    id: '2',
    slug: 'ethereum',
    symbol: 'eth',
    name: 'Ethereum',
    imageUrl: null,
    rank: 2,
    price: 3456.7,
    change24hPct: -1.25,
    marketCap: 415_000_000_000,
    volume24h: 18_000_000_000,
    circulatingSupply: 120_000_000,
    lastUpdatedAt: '2026-10-10T00:00:00Z',
    currency: 'USD',
  },
]

describe('CoinTable', () => {
  it('renders a row per coin with formatted values and detail links', async () => {
    renderWithProviders(<CoinTable coins={coins} />)

    const btcLink = await screen.findByRole('link', { name: /bitcoin/i })
    expect(btcLink).toHaveAttribute('href', '/coins/bitcoin')

    const btcRow = btcLink.closest('tr')!
    expect(within(btcRow).getByText('$67,123.45')).toBeInTheDocument()
    expect(within(btcRow).getByText('+2.50%')).toBeInTheDocument()
    expect(within(btcRow).getByText('$1.32T')).toBeInTheDocument()

    expect(screen.getByText('-1.25%')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /watchlist/i })).not.toBeInTheDocument()
  })

  it('shows sequential row numbers from rowOffset', async () => {
    renderWithProviders(<CoinTable coins={coins} rowOffset={50} />)

    const btcLink = await screen.findByRole('link', { name: /bitcoin/i })
    const btcRow = btcLink.closest('tr')!
    expect(within(btcRow).getByText(/^51$/)).toBeInTheDocument()
    expect(within(btcRow).queryByText(/^1$/)).not.toBeInTheDocument()

    const ethLink = screen.getByRole('link', { name: /ethereum/i })
    const ethRow = ethLink.closest('tr')!
    expect(within(ethRow).getByText(/^52$/)).toBeInTheDocument()
    expect(within(ethRow).queryByText(/^2$/)).not.toBeInTheDocument()
  })

  it('cycles price sort between desc and asc', async () => {
    const onSortChange = vi.fn()
    renderWithProviders(<CoinTable coins={coins} sort="price_desc" onSortChange={onSortChange} />)

    await userEvent.click(await screen.findByRole('button', { name: /price/i }))
    expect(onSortChange).toHaveBeenCalledWith('price_asc')
  })

  it('shows star buttons when watched slugs are provided', async () => {
    renderWithProviders(<CoinTable coins={coins} watchedSlugs={new Set(['bitcoin'])} />)

    expect(
      await screen.findByRole('button', { name: 'Remove Bitcoin from watchlist' }),
    ).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByRole('button', { name: 'Add Ethereum to watchlist' })).toHaveAttribute(
      'aria-pressed',
      'false',
    )
  })

  it('shows an empty state', async () => {
    renderWithProviders(<CoinTable coins={[]} />)
    expect(await screen.findByText('No coins found.')).toBeInTheDocument()
  })

  it('renders quick-compare toggles and enforces maxCompare limit', async () => {
    const onToggleCompare = vi.fn()
    renderWithProviders(
      <CoinTable
        coins={coins}
        selectedCompareSlugs={new Set(['bitcoin'])}
        onToggleCompare={onToggleCompare}
        maxCompare={1}
      />,
    )

    // The mobile toggle sits inside the name cell and the desktop one in its own
    // column; both stay in the DOM, so query the first of each.
    const btcCompare = (await screen.findAllByRole('button', {
      name: 'Remove Bitcoin from comparison',
    }))[0]!
    expect(btcCompare).toHaveAttribute('aria-pressed', 'true')
    expect(btcCompare).not.toBeDisabled()

    const ethCompare = screen.getAllByRole('button', { name: 'Add Ethereum to comparison' })[0]
    expect(ethCompare).toHaveAttribute('aria-pressed', 'false')
    expect(ethCompare).toBeDisabled()

    await userEvent.click(btcCompare)
    expect(onToggleCompare).toHaveBeenCalledWith('bitcoin')
  })
})
