import { queryOptions } from '@tanstack/react-query'
import type { Client } from 'openapi-fetch'

import { api, unwrap } from '@/lib/api/client'
import type { paths } from '@/lib/api/schema'

import type { CreateWithdrawalRequest, SimulateDepositRequest, WalletPinnedPaths } from './types'

/**
 * The shared openapi-fetch client re-typed with the pinned wallet routes.
 * `schema.d.ts` does not carry them yet; once regenerated the intersection is a
 * no-op (or surfaces a mismatch at typecheck, which is exactly when we want to
 * reconcile). Auth headers + 401-refresh still flow through the shared client.
 */
const walletClient = api as unknown as Client<paths & WalletPinnedPaths>

/**
 * TanStack Query key factory — every wallet query and mutation invalidation
 * goes through these keys.
 */
export const walletKeys = {
  all: ['wallet'] as const,
  networks: () => [...walletKeys.all, 'networks'] as const,
  depositAddress: (network: string) => [...walletKeys.all, 'deposit-address', network] as const,
  deposits: () => [...walletKeys.all, 'deposits'] as const,
  withdrawals: () => [...walletKeys.all, 'withdrawals'] as const,
}

/** Poll cadence for live confirmation progress (deposits) and review states. */
const LIVE_POLL_MS = 5_000

// ---------------------------------------------------------------------------
// Raw calls
// ---------------------------------------------------------------------------

export const walletApi = {
  networks: () => unwrap(walletClient.GET('/api/wallet/networks')),
  depositAddress: (network: string) =>
    unwrap(walletClient.GET('/api/wallet/deposit-addresses', { params: { query: { network } } })),
  deposits: () => unwrap(walletClient.GET('/api/wallet/deposits', { params: { query: {} } })),
  withdrawals: () => unwrap(walletClient.GET('/api/wallet/withdrawals', { params: { query: {} } })),
  simulateDeposit: (body: SimulateDepositRequest) =>
    unwrap(walletClient.POST('/api/wallet/deposits/simulate', { body })),
  createWithdrawal: (body: CreateWithdrawalRequest) =>
    unwrap(walletClient.POST('/api/wallet/withdrawals', { body })),
}

// ---------------------------------------------------------------------------
// Query options
// ---------------------------------------------------------------------------

export const walletQueries = {
  networks: () =>
    queryOptions({
      queryKey: walletKeys.networks(),
      queryFn: walletApi.networks,
      staleTime: 60_000,
    }),
  depositAddress: (network: string) =>
    queryOptions({
      queryKey: walletKeys.depositAddress(network),
      queryFn: () => walletApi.depositAddress(network),
      // Address is stable per user+network once created; errors are retried by the query.
      staleTime: Infinity,
    }),
  deposits: () =>
    queryOptions({
      queryKey: walletKeys.deposits(),
      queryFn: walletApi.deposits,
      // Live confirmation progress: poll while the page is open and the tab visible.
      refetchInterval: LIVE_POLL_MS,
    }),
  withdrawals: () =>
    queryOptions({
      queryKey: walletKeys.withdrawals(),
      queryFn: walletApi.withdrawals,
      // Review/approval/broadcast states move server-side; poll for them.
      refetchInterval: LIVE_POLL_MS,
    }),
}
