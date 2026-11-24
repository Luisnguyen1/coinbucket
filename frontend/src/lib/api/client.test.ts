import { describe, expect, it } from 'vitest'

import { ApiError, unwrap } from './client'

function failure(status: number, headers: Record<string, string> = {}) {
  return unwrap(
    Promise.resolve({
      error: { title: 'Problem', status },
      response: new Response(null, { status, headers }),
    }),
  ).catch((error: unknown) => error)
}

describe('unwrap', () => {
  it('keeps a Retry-After delay in seconds', async () => {
    const error = await failure(429, { 'Retry-After': '42' })

    expect(error).toBeInstanceOf(ApiError)
    expect((error as ApiError).retryAfterSeconds).toBe(42)
  })

  it('converts an HTTP date Retry-After into seconds', async () => {
    const at = new Date(Date.now() + 30_000).toUTCString()
    const error = await failure(429, { 'Retry-After': at })

    expect((error as ApiError).retryAfterSeconds).toBeGreaterThan(25)
    expect((error as ApiError).retryAfterSeconds).toBeLessThanOrEqual(30)
  })

  it('has no wait time when the header is missing', async () => {
    const error = await failure(500)

    expect((error as ApiError).retryAfterSeconds).toBeNull()
  })
})
