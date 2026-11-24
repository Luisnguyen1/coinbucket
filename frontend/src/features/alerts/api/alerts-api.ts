import { queryOptions } from '@tanstack/react-query'
import type { Client } from 'openapi-fetch'

import { api, unwrap } from '@/lib/api/client'
import type { paths } from '@/lib/api/schema'

import type { AlertsPinnedPaths, CreatePriceAlertRequest, PriceAlertStatusFilter } from './types'

/**
 * The shared openapi-fetch client re-typed with the pinned alert routes
 * (wallet-feature pattern). `schema.d.ts` does not carry them yet; once
 * regenerated the intersection is a no-op or surfaces a mismatch at
 * typecheck — exactly when we want to reconcile.
 */
const alertsClient = api as unknown as Client<paths & AlertsPinnedPaths>

/** Query key factory — every alert query and mutation invalidation goes through these. */
export const alertKeys = {
  all: ['market', 'alerts'] as const,
  list: (status: PriceAlertStatusFilter) => [...alertKeys.all, status ?? 'all'] as const,
}

export const alertsApi = {
  list: (status: PriceAlertStatusFilter) =>
    unwrap(alertsClient.GET('/api/market/alerts', { params: { query: { status } } })),
  create: (body: CreatePriceAlertRequest) =>
    unwrap(alertsClient.POST('/api/market/alerts', { body: body as never })),
  remove: (id: string) =>
    unwrap(alertsClient.DELETE('/api/market/alerts/{id}', { params: { path: { id } } })),
}

export const alertQueries = {
  list: (status: PriceAlertStatusFilter) =>
    queryOptions({ queryKey: alertKeys.list(status), queryFn: () => alertsApi.list(status) }),
}
