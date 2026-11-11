import { describe, expect, it } from 'vitest'

import type { TradingPair } from '../api/types'
import { validateOrderForm, type OrderFormInput } from './validation'

const PAIR: TradingPair = {
  symbol: 'btcusdt',
  baseAsset: 'BTC',
  quoteAsset: 'USDT',
  status: 'trading',
  tickSize: '0.01',
  stepSize: '0.0001',
  minNotional: '5',
}

const BASE: OrderFormInput = {
  side: 'buy',
  type: 'limit',
  timeInForce: 'gtc',
  stp: 'none',
  price: '50000.00',
  quantity: '0.001',
  stopPrice: '',
}

describe('order form validation (server filter mirror)', () => {
  it('accepts a valid limit order', () => {
    expect(validateOrderForm(BASE, PAIR)).toEqual([])
  })

  it('requires a positive on-tick price for limit orders', () => {
    expect(validateOrderForm({ ...BASE, price: '' }, PAIR).map((i) => i.key)).toContain(
      'trading.validation.priceRequired',
    )
    expect(validateOrderForm({ ...BASE, price: '0' }, PAIR).map((i) => i.key)).toContain(
      'trading.validation.priceRequired',
    )
    expect(validateOrderForm({ ...BASE, price: '50000.555' }, PAIR).map((i) => i.key)).toContain(
      'trading.validation.priceTick',
    )
  })

  it('enforces stepSize on quantity', () => {
    const issues = validateOrderForm({ ...BASE, quantity: '0.00015' }, PAIR)
    expect(issues.map((i) => i.key)).toContain('trading.validation.quantityStep')
    expect(issues[0]!.values).toEqual({ step: '0.0001' })
  })

  it('rejects below minNotional with the threshold in the message values', () => {
    const issues = validateOrderForm({ ...BASE, price: '2.00', quantity: '0.0001' }, PAIR) // total 0.0002 < 5
    const issue = issues.find((i) => i.key === 'trading.validation.minNotional')
    expect(issue?.values).toEqual({ min: '5', quote: 'USDT' })
  })

  it('market orders need no price but still validate quantity and notional is skipped', () => {
    const issues = validateOrderForm({ ...BASE, type: 'market', price: '' }, PAIR)
    expect(issues).toEqual([])

    expect(
      validateOrderForm({ ...BASE, type: 'market', price: '', quantity: '0.00105' }, PAIR).map(
        (i) => i.key,
      ),
    ).toContain('trading.validation.quantityStep')
  })

  it('stop-limit requires an on-tick trigger price', () => {
    const issues = validateOrderForm({ ...BASE, type: 'stop-limit', stopPrice: '' }, PAIR)
    expect(issues.map((i) => i.key)).toContain('trading.validation.stopRequired')

    expect(
      validateOrderForm({ ...BASE, type: 'stop-limit', stopPrice: '51000.999' }, PAIR).map(
        (i) => i.key,
      ),
    ).toContain('trading.validation.priceTick')
  })

  it('flags empty quantity for every order type', () => {
    expect(validateOrderForm({ ...BASE, quantity: '' }, PAIR).map((i) => i.key)).toContain(
      'trading.validation.quantityRequired',
    )
  })
})
