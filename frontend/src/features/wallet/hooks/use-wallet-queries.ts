import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

import { walletApi, walletKeys, walletQueries } from '../api/wallet-api'
import type { CreateWithdrawalRequest, SimulateDepositRequest } from '../api/types'

/** Public chain/asset registry — drives the network tabs and selects. */
export function useWalletNetworks() {
  return useQuery(walletQueries.networks())
}

/** The caller's deposit address on one network (created on first call). */
export function useDepositAddress(network: string, enabled: boolean) {
  return useQuery({ ...walletQueries.depositAddress(network), enabled })
}

/** Deposit history — polled every 5s so confirmations progress live. */
export function useDeposits(enabled: boolean) {
  return useQuery({ ...walletQueries.deposits(), enabled })
}

/** Withdrawal history — polled every 5s for review/broadcast states. */
export function useWithdrawals(enabled: boolean) {
  return useQuery({ ...walletQueries.withdrawals(), enabled })
}

/** Dev-only self-service deposit generator (route only exists in Development). */
export function useSimulateDeposit() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: SimulateDepositRequest) => walletApi.simulateDeposit(body),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: walletKeys.deposits() }),
  })
}

/** Creates a withdrawal; invalidates history + trading balances (funds are locked at creation). */
export function useCreateWithdrawal(onCreated: () => void) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (body: CreateWithdrawalRequest) => walletApi.createWithdrawal(body),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: walletKeys.withdrawals() })
      void queryClient.invalidateQueries({ queryKey: ['trading', 'assets'] })
      onCreated()
    },
  })
}

/** i18n keys for mapped wallet API error codes (typed for the t() call sites). */
export type WalletErrorI18nKey =
  | 'wallet.errors.AmountBelowMinimum'
  | 'wallet.errors.AddressInvalid'
  | 'wallet.errors.WithdrawalsDisabled'
  | 'wallet.errors.DepositsDisabled'
  | 'wallet.errors.NetworkUnavailable'
  | 'wallet.errors.AssetNotOnNetwork'
  | 'wallet.errors.InsufficientFunds'
  | 'wallet.errors.KycLimit'

/** Maps wallet API error codes to i18n keys; undefined when no mapping exists. */
export function walletErrorKey(code: string | undefined): WalletErrorI18nKey | undefined {
  if (!code) return undefined
  if (code === 'Wallet.AmountBelowMinimum') return 'wallet.errors.AmountBelowMinimum'
  if (code === 'Wallet.AddressInvalid') return 'wallet.errors.AddressInvalid'
  if (code === 'Wallet.WithdrawalsDisabled') return 'wallet.errors.WithdrawalsDisabled'
  if (code === 'Wallet.DepositsDisabled') return 'wallet.errors.DepositsDisabled'
  if (code === 'Wallet.NetworkNotFound' || code === 'Wallet.NetworkInactive')
    return 'wallet.errors.NetworkUnavailable'
  if (code === 'Wallet.AssetNotOnNetwork') return 'wallet.errors.AssetNotOnNetwork'
  if (code === 'Ledger.InsufficientFunds') return 'wallet.errors.InsufficientFunds'
  if (code.startsWith('Kyc.')) return 'wallet.errors.KycLimit'
  return undefined
}
