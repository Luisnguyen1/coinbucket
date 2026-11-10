import { describe, expect, it } from 'vitest'

import { describeExternalError } from './external-errors'

describe('describeExternalError', () => {
  it('explains that an existing account must link Google from settings', () => {
    expect(describeExternalError('Identity.ExternalAccountNotLinked')).toMatch(
      /already has a CoinBucket account/i,
    )
  })

  it('explains a conflict with another account', () => {
    expect(describeExternalError('Identity.ExternalLoginAlreadyLinked')).toMatch(
      /linked to another CoinBucket account/i,
    )
  })

  it('explains a lockout with the wait time', () => {
    expect(describeExternalError('Identity.LockedOut')).toMatch(/15 minutes/i)
  })

  it('falls back for unknown codes', () => {
    expect(describeExternalError('Identity.SomethingNew')).toMatch(/could not complete/i)
    expect(describeExternalError('')).toMatch(/could not complete/i)
  })
})
