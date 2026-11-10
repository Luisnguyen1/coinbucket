import { describe, expect, it } from 'vitest'

import { callbackSearchSchema } from './auth.callback'

describe('callbackSearchSchema', () => {
  it('keeps an internal return path and the error code', () => {
    const parsed = callbackSearchSchema.parse({
      returnUrl: '/settings/profile',
      error: 'Identity.ExternalAccountNotLinked',
    })

    expect(parsed.returnUrl).toBe('/settings/profile')
    expect(parsed.error).toBe('Identity.ExternalAccountNotLinked')
  })

  it('drops an absolute or protocol-relative return path', () => {
    expect(
      callbackSearchSchema.parse({ returnUrl: 'https://evil.example' }).returnUrl,
    ).toBeUndefined()
    expect(callbackSearchSchema.parse({ returnUrl: '//evil.example' }).returnUrl).toBeUndefined()
  })

  it('tolerates missing search values', () => {
    const parsed = callbackSearchSchema.parse({})

    expect(parsed.returnUrl).toBeUndefined()
    expect(parsed.error).toBeUndefined()
  })
})
