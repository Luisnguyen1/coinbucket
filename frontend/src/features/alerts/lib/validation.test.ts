import type { TFunction } from 'i18next'
import { describe, expect, it } from 'vitest'

import { makeAlertSchema } from './validation'

// Plain key echo; cast to satisfy i18next's branded TFunction parameter.
const t = ((key: string) => key) as unknown as TFunction

describe('makeAlertSchema per-kind validation', () => {
  const schema = makeAlertSchema(t)

  it('accepts a positive price for above/below kinds', () => {
    for (const kind of ['above', 'below'] as const) {
      const result = schema.safeParse({ kind, value: '65000', percent: '' })
      expect(result.success).toBe(true)
    }
  })

  it('rejects a missing or non-positive price for above/below kinds', () => {
    for (const value of ['', '   ', '0', '-1', 'abc']) {
      const result = schema.safeParse({ kind: 'above', value, percent: '' })
      expect(result.success).toBe(false)
      if (!result.success) {
        expect(result.error.issues[0]?.path).toEqual(['value'])
      }
    }
  })

  it('ignores the percent field for price kinds', () => {
    const result = schema.safeParse({ kind: 'below', value: '100.5', percent: 'bogus' })
    expect(result.success).toBe(true)
  })

  it('accepts a positive percent for percent kinds', () => {
    for (const kind of ['percentUp', 'percentDown'] as const) {
      const result = schema.safeParse({ kind, value: '', percent: '10' })
      expect(result.success).toBe(true)
    }
  })

  it('rejects a missing or non-positive percent for percent kinds', () => {
    for (const percent of ['', ' ', '0', '-5', 'oops']) {
      const result = schema.safeParse({ kind: 'percentUp', value: '', percent })
      expect(result.success).toBe(false)
      if (!result.success) {
        expect(result.error.issues[0]?.path).toEqual(['percent'])
      }
    }
  })

  it('rejects a percent above 1000 (typo guard)', () => {
    const result = schema.safeParse({ kind: 'percentDown', value: '', percent: '1001' })
    expect(result.success).toBe(false)
    if (!result.success) {
      expect(result.error.issues[0]?.message).toBe('market.alerts.validation.percentMax')
    }
  })

  it('ignores the value field for percent kinds', () => {
    const result = schema.safeParse({ kind: 'percentUp', value: 'not-a-number', percent: '2.5' })
    expect(result.success).toBe(true)
  })
})
