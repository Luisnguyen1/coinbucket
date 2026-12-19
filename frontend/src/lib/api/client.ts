import createClient from 'openapi-fetch'

import type { paths } from './schema'
import type { ProblemDetails } from './types'

/** Thrown by `unwrap` for any non-2xx response. Carries RFC 7807 problem details when present. */
export class ApiError extends Error {
  readonly status: number
  readonly problem: ProblemDetails | undefined
  private readonly retryAfter: number | null

  constructor(status: number, problem?: ProblemDetails, retryAfter: number | null = null) {
    super(problem?.detail ?? problem?.title ?? `Request failed with status ${status}`)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
    this.retryAfter = retryAfter
  }

  /** Field validation errors keyed by (camelCase) property name, if the API returned any. */
  get fieldErrors(): Record<string, string[]> {
    return this.problem?.errors ?? {}
  }

  /** Seconds to wait before retrying, taken from the `Retry-After` response header. */
  get retryAfterSeconds(): number | null {
    return this.retryAfter
  }
}

type AuthHandlers = {
  getAccessToken: () => string | null
  /** Refreshes the session; resolves to the new access token or null when the session is gone. */
  refresh: () => Promise<string | null>
}

let authHandlers: AuthHandlers = {
  getAccessToken: () => null,
  refresh: async () => null,
}

/** Wired up by the auth feature so this module stays free of feature imports. */
export function setAuthHandlers(handlers: AuthHandlers) {
  authHandlers = handlers
}

const AUTH_ENDPOINTS = [
  '/api/auth/login',
  '/api/auth/login/2fa',
  '/api/auth/register',
  '/api/auth/refresh',
  '/api/auth/verify-email',
  '/api/auth/forgot-password',
  '/api/auth/reset-password',
  '/api/auth/passkeys/login/options',
  '/api/auth/passkeys/login/verify',
  '/api/auth/passkeys/passwordless/options',
  '/api/auth/passkeys/passwordless/verify',
]

let refreshInFlight: Promise<string | null> | null = null

function refreshOnce(): Promise<string | null> {
  refreshInFlight ??= authHandlers.refresh().finally(() => {
    refreshInFlight = null
  })
  return refreshInFlight
}

/** Attaches the bearer token and transparently retries once after refreshing on a 401. */
export async function authFetch(request: Request): Promise<Response> {
  const retry = request.clone()
  const token = authHandlers.getAccessToken()
  if (token) request.headers.set('Authorization', `Bearer ${token}`)

  const response = await fetch(request)
  const isAuthEndpoint = AUTH_ENDPOINTS.some((p) => new URL(request.url).pathname === p)
  if (response.status !== 401 || isAuthEndpoint) return response

  const newToken = await refreshOnce()
  if (!newToken) return response
  retry.headers.set('Authorization', `Bearer ${newToken}`)
  return fetch(retry)
}

/** True when the API rejected a request with the given stable business code. */
export function isProblemCode(error: unknown, code: string): boolean {
  return error instanceof ApiError && error.problem?.code === code
}

export const api = createClient<paths>({
  baseUrl: window.location.origin,
  credentials: 'include',
  fetch: authFetch,
})

/** Converts an openapi-fetch result into data-or-throw, which is what TanStack Query expects. */
export async function unwrap<T>(
  promise: Promise<{ data?: T; error?: unknown; response: Response }>,
): Promise<T> {
  const { data, error, response } = await promise
  if (!response.ok) {
    throw new ApiError(
      response.status,
      (error ?? undefined) as ProblemDetails | undefined,
      parseRetryAfter(response.headers.get('Retry-After')),
    )
  }
  return data as T
}

/** Parses a `Retry-After` header (delay in seconds or an HTTP date) into seconds. */
function parseRetryAfter(header: string | null): number | null {
  if (!header) return null

  const seconds = Number(header)
  if (Number.isFinite(seconds)) return Math.max(0, Math.ceil(seconds))

  const date = Date.parse(header)
  if (Number.isNaN(date)) return null

  return Math.max(0, Math.ceil((date - Date.now()) / 1000))
}
