/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Sentry DSN. Empty or missing disables frontend error tracking (OBS-002). */
  readonly VITE_SENTRY_DSN?: string
  /** Environment tag reported to Sentry (development, staging, production). */
  readonly VITE_APP_ENV?: string
  /** Release tag reported to Sentry; CI sets it to the deployed git SHA. */
  readonly VITE_APP_RELEASE?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
