import { screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'

import { renderWithProviders } from '@/test/render'

import { Footer } from './footer'
import { Header } from './header'

describe('app shell', () => {
  it('header renders brand, nav links and preference switchers in the active language', async () => {
    renderWithProviders(<Header hubStatus="live" />)

    expect(await screen.findByRole('link', { name: 'Markets' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Insights' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Screener' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Compare' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'AI Analyst' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Watchlist' })).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Ask AI' })).toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Trade' })).not.toBeInTheDocument()
    expect(screen.queryByRole('link', { name: 'Wallet' })).not.toBeInTheDocument()
    // Live indicator with localized label (desktop copy).
    expect(screen.getByTitle('Real-time price feed')).toHaveTextContent('Live')
    // Preference controls expose localized names.
    expect(screen.getAllByRole('button', { name: 'Language' }).length).toBeGreaterThan(0)
    expect(screen.getAllByRole('button', { name: 'Display currency' }).length).toBeGreaterThan(0)
  })

  it('footer renders disclaimer, product links and copyright', async () => {
    renderWithProviders(<Footer />)

    expect(
      await screen.findByText('Market data is for information only and is not financial advice.'),
    ).toBeInTheDocument()
    expect(screen.getByText(/All rights reserved/)).toBeInTheDocument()
    expect(screen.getAllByRole('link', { name: 'Markets' }).length).toBeGreaterThan(0)
    expect(screen.getByRole('link', { name: 'Insights' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Screener' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Compare' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'AI Analyst' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Price Alerts' })).toBeInTheDocument()
  })
})
