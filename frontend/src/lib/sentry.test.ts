import * as Sentry from '@sentry/react'
import { afterEach, describe, expect, it, vi } from 'vitest'

import { initSentry } from './sentry'

vi.mock('@sentry/react', () => ({ init: vi.fn() }))

describe('initSentry (OBS-002)', () => {
  afterEach(() => {
    vi.unstubAllEnvs()
    vi.mocked(Sentry.init).mockClear()
  })

  it('stays disabled when no DSN is configured', () => {
    vi.stubEnv('VITE_SENTRY_DSN', '')

    expect(initSentry()).toBe(false)
    expect(Sentry.init).not.toHaveBeenCalled()
  })

  it('initializes with the configured environment and release tags', () => {
    vi.stubEnv('VITE_SENTRY_DSN', 'https://public@sentry.example/42')
    vi.stubEnv('VITE_APP_ENV', 'staging')
    vi.stubEnv('VITE_APP_RELEASE', 'abc123')

    expect(initSentry()).toBe(true)
    expect(Sentry.init).toHaveBeenCalledWith({
      dsn: 'https://public@sentry.example/42',
      environment: 'staging',
      release: 'abc123',
      dataCollection: {
        userInfo: false,
        cookies: false,
        httpHeaders: false,
        httpBodies: [],
        stackFrameVariables: false,
        urlQueryParams: { deny: ['code', 'token', 'access_token', 'refresh_token'] },
      },
    })
  })

  it('falls back to the Vite mode when deployment tags are missing', () => {
    vi.stubEnv('VITE_SENTRY_DSN', 'https://public@sentry.example/42')
    vi.stubEnv('VITE_APP_ENV', '')
    vi.stubEnv('VITE_APP_RELEASE', '')

    expect(initSentry()).toBe(true)
    expect(Sentry.init).toHaveBeenCalledWith(
      expect.objectContaining({
        environment: 'test',
        release: 'coinbucket-web@test',
      }),
    )
  })
})
