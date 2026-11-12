import { screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'

import type * as ClientModule from '@/lib/api/client'
import { api } from '@/lib/api/client'
import { renderWithProviders } from '@/test/render'

import type { PairTicker, TradingFees, TradingPair } from '../api/types'
import { TickerBar } from './ticker-bar'

// Live-verified wire shapes: TickerDto with changePercent as a PERCENT value
// ("0.0214" = +0.0214%), MyFeesDto with integer basis points.
const TICKER: PairTicker = {
  pair: 'BTCUSDT',
  lastPrice: '63039.26',
  changePercent: '1.5', // +1.5% on the wire — the display must NOT ×100 it
  highPrice: '63143.99',
  lowPrice: '62971.24',
  volumeBase: '0.044503',
  volumeQuote: '2805.61075414',
  bestBid: '63039.26',
  bestAsk: '63061.95',
}

const FEES: TradingFees = {
  tier: 1,
  makerBps: 10,
  takerBps: 10,
  volume30dUsd: '0',
  nextTierVolumeUsd: null,
}

vi.mock('@/lib/api/client', async (importOriginal) => {
  const actual = await importOriginal<typeof ClientModule>()
  // openapi-fetch result shape ({ data, response }) — unwrap consumes that.
  const ok = (data: unknown) => ({ data, response: { ok: true } })
  return {
    ...actual,
    api: {
      GET: vi.fn(async (path: string) => {
        if (path.includes('/ticker')) return ok(TICKER)
        if (path.includes('/fees')) return ok(FEES)
        return ok([])
      }),
      POST: vi.fn(async () => ok({})),
      DELETE: vi.fn(async () => ok({})),
      PATCH: vi.fn(async () => ok({})),
    },
  }
})

const PAIR: TradingPair = {
  symbol: 'BTCUSDT',
  baseAsset: 'BTC',
  quoteAsset: 'USDT',
  status: 'trading',
  tickSize: '0.01',
  stepSize: '0.000001',
  minNotional: '10',
}

describe('TickerBar wire-shape reconciliation', () => {
  it('renders changePercent as a percent (no ×100) with highPrice/lowPrice fields', async () => {
    renderWithProviders(<TickerBar pair={PAIR} showPairDropdown={false} hubStatus="live" />)

    // "+1.50%" — the wire value 1.5 is already percent-scaled.
    expect(await screen.findByText('+1.50%')).toBeInTheDocument()
    // highPrice/lowPrice (the pinned names "high"/"low" are gone).
    expect(await screen.findByText('63,143.99')).toBeInTheDocument()
    expect(await screen.findByText('62,971.24')).toBeInTheDocument()
    expect(await screen.findByText('63,039.26')).toBeInTheDocument()
  })

  it('renders null ticker stats as em-dashes (no trades in the 24h window)', async () => {
    vi.mocked(api.GET).mockImplementation(async (path: string) => {
      const ok = (data: unknown) => ({ data, response: { ok: true } })
      if (path.includes('/ticker'))
        return ok({
          ...TICKER,
          lastPrice: null,
          changePercent: null,
          highPrice: null,
          lowPrice: null,
        })
      if (path.includes('/fees')) return ok(FEES)
      return ok([])
    })

    renderWithProviders(<TickerBar pair={PAIR} showPairDropdown={false} hubStatus="live" />)

    // Null lastPrice/highPrice/lowPrice render em-dashes; no fake "+0.00%".
    expect(await screen.findAllByText('—')).not.toHaveLength(0)
    expect(screen.queryByText('+0.00%')).not.toBeInTheDocument()
  })
})
