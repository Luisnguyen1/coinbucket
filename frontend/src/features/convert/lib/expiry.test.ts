import { describe, expect, it } from 'vitest'

import { elapsedFraction, isExpired, secondsLeft } from './expiry'

const NOW = Date.UTC(2026, 10, 12, 12, 0, 0)
const inSeconds = (s: number) => new Date(NOW + s * 1000).toISOString()

describe('secondsLeft', () => {
  it('rounds partial seconds up to whole seconds', () => {
    expect(secondsLeft(inSeconds(14.2), NOW)).toBe(15)
    expect(secondsLeft(inSeconds(0.1), NOW)).toBe(1)
  })

  it('never goes below zero', () => {
    expect(secondsLeft(inSeconds(-3), NOW)).toBe(0)
    expect(secondsLeft(inSeconds(0), NOW)).toBe(0)
  })

  it('treats an unparsable timestamp as already gone', () => {
    expect(secondsLeft('not-a-date', NOW)).toBe(0)
  })
})

describe('isExpired', () => {
  it('is false while seconds remain', () => {
    expect(isExpired(inSeconds(1), NOW)).toBe(false)
    expect(isExpired(inSeconds(15), NOW)).toBe(false)
  })

  it('is true at and past the expiry moment', () => {
    expect(isExpired(inSeconds(0), NOW)).toBe(true)
    expect(isExpired(inSeconds(-1), NOW)).toBe(true)
  })
})

describe('elapsedFraction', () => {
  it('grows from 0 to 1 across a 15s window', () => {
    const expiresAt = inSeconds(15)
    expect(elapsedFraction(expiresAt, NOW)).toBe(0)
    expect(elapsedFraction(expiresAt, NOW + 7500)).toBeCloseTo(0.5)
    expect(elapsedFraction(expiresAt, NOW + 15_000)).toBe(1)
  })

  it('clamps past-the-end values to 1', () => {
    expect(elapsedFraction(inSeconds(15), NOW + 60_000)).toBe(1)
  })

  it('returns 1 for a degenerate window', () => {
    expect(elapsedFraction('not-a-date', NOW)).toBe(1)
  })
})
