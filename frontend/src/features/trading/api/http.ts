import { getAccessToken } from '@/features/auth/hooks/use-auth'
import { tryRefresh } from '@/features/auth/store'
import { ApiError } from '@/lib/api/client'
import type { ProblemDetails } from '@/lib/api/types'

/**
 * Fetch wrapper for the trading endpoints, which are not yet in the generated
 * OpenAPI schema (backend Wave 3A lands in parallel). Mirrors the behavior of
 * `lib/api/client`'s typed pipeline: bearer attach, RFC 7807 problem parsing and
 * a single silent refresh + retry on 401. Collapses into the typed client at the
 * schema regen.
 */

async function request<T>(path: string, init: RequestInit = {}, retry = true): Promise<T> {
  const token = getAccessToken()
  const headers = new Headers(init.headers)
  if (token) headers.set('Authorization', `Bearer ${token}`)
  if (init.body !== undefined && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }

  const response = await fetch(path, { ...init, headers, credentials: 'include' })

  if (response.status === 401 && retry) {
    const refreshed = await tryRefresh()
    if (refreshed) return request<T>(path, init, false)
  }

  if (!response.ok) {
    const problem = (await response.json().catch(() => undefined)) as ProblemDetails | undefined
    throw new ApiError(response.status, problem)
  }

  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

export const tradingHttp = {
  get: <T>(path: string) => request<T>(path),
  post: <T>(path: string, body: unknown, headers?: Record<string, string>) =>
    request<T>(path, { method: 'POST', body: JSON.stringify(body), headers }),
  delete: <T>(path: string) => request<T>(path, { method: 'DELETE' }),
  patch: <T>(path: string, body: unknown) =>
    request<T>(path, { method: 'PATCH', body: JSON.stringify(body) }),
}
