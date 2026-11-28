import * as Sentry from '@sentry/react'

/**
 * OBS-002: frontend error tracking. Initialization is skipped unless VITE_SENTRY_DSN is set at build
 * time, so local development and tests never send events. The DSN is a public, write-only key.
 */
export function initSentry(): boolean {
  const dsn = import.meta.env.VITE_SENTRY_DSN
  if (!dsn) {
    return false
  }

  Sentry.init({
    dsn,
    environment: import.meta.env.VITE_APP_ENV || import.meta.env.MODE,
    // Always tag a release so events can be tied to the deployed build (CI passes the git SHA).
    release: import.meta.env.VITE_APP_RELEASE || `coinbucket-web@${import.meta.env.MODE}`,
    // Error events need stack traces, not user data: keep cookies, bodies, headers, locals and auth
    // query parameters out of the payload (security.md: never log tokens, passwords or full PII).
    dataCollection: {
      userInfo: false,
      cookies: false,
      httpHeaders: false,
      httpBodies: [],
      stackFrameVariables: false,
      urlQueryParams: { deny: ['code', 'token', 'access_token', 'refresh_token'] },
    },
  })
  return true
}
