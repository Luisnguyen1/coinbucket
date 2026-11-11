import type { OrderSide, OrderType, StpMode, TimeInForce, TradingPair } from '../api/types'
import { dec, isMultipleOf, multiply } from './math'

/**
 * Client-side mirror of the server's order filters. Returns field-keyed issues
 * (i18n keys + interpolation args); empty array = submittable.
 */

export type OrderFormIssue = {
  field: 'price' | 'quantity' | 'stopPrice' | 'total' | 'form'
  key: string // trading.validation.* i18n key
  values?: Record<string, string | number>
}

export type OrderFormInput = {
  side: OrderSide
  type: OrderType
  timeInForce: TimeInForce
  stp: StpMode
  price: string
  quantity: string
  stopPrice: string
}

export function validateOrderForm(input: OrderFormInput, pair: TradingPair): OrderFormIssue[] {
  const issues: OrderFormIssue[] = []
  const quantity = dec(input.quantity)

  if (!quantity || quantity.lte(0)) {
    issues.push({ field: 'quantity', key: 'trading.validation.quantityRequired' })
  } else if (!isMultipleOf(input.quantity, pair.stepSize)) {
    issues.push({
      field: 'quantity',
      key: 'trading.validation.quantityStep',
      values: { step: pair.stepSize },
    })
  }

  const needsPrice = input.type === 'limit' || input.type === 'stop-limit'
  const price = dec(input.price)

  if (needsPrice) {
    if (!price || price.lte(0)) {
      issues.push({ field: 'price', key: 'trading.validation.priceRequired' })
    } else if (!isMultipleOf(input.price, pair.tickSize)) {
      issues.push({
        field: 'price',
        key: 'trading.validation.priceTick',
        values: { tick: pair.tickSize },
      })
    }
  }

  if (input.type === 'stop-limit') {
    const stopPrice = dec(input.stopPrice)
    if (!stopPrice || stopPrice.lte(0)) {
      issues.push({ field: 'stopPrice', key: 'trading.validation.stopRequired' })
    } else if (!isMultipleOf(input.stopPrice, pair.tickSize)) {
      issues.push({
        field: 'stopPrice',
        key: 'trading.validation.priceTick',
        values: { tick: pair.tickSize },
      })
    }
  }

  // Minimum notional applies whenever a limit price exists (limit + stop-limit).
  if (needsPrice && price && price.gt(0) && quantity && quantity.gt(0)) {
    const total = multiply(input.price, input.quantity)
    const notional = dec(total)
    const min = dec(pair.minNotional)
    if (notional && min && notional.lt(min)) {
      issues.push({
        field: 'total',
        key: 'trading.validation.minNotional',
        values: { min: pair.minNotional, quote: pair.quoteAsset },
      })
    }
  }

  return issues
}

/** First issue for a field, for inline error text under an input. */
export function issueForField(issues: OrderFormIssue[], field: OrderFormIssue['field']) {
  return issues.find((issue) => issue.field === field)
}
