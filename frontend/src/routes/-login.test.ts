import { describe, expect, it } from 'vitest'

import { loginSearchSchema } from './login'

describe('loginSearchSchema', () => {
  it('accepts the reset flag as a number', () => {
    // The router JSON-parses `?reset=1` into a number.
    expect(loginSearchSchema.parse({ reset: 1 }).reset).toBe(1)
  })

  it('accepts the reset flag as a string', () => {
    expect(loginSearchSchema.parse({ reset: '1' }).reset).toBe(1)
  })

  it('ignores an unknown reset value', () => {
    expect(loginSearchSchema.parse({ reset: 'yes' }).reset).toBeUndefined()
  })

  it('keeps in-app redirects and drops open redirects', () => {
    expect(loginSearchSchema.parse({ redirect: '/watchlist' }).redirect).toBe('/watchlist')
    expect(loginSearchSchema.parse({ redirect: '//evil.example' }).redirect).toBeUndefined()
    expect(loginSearchSchema.parse({ redirect: 'https://evil.example' }).redirect).toBeUndefined()
  })
})
