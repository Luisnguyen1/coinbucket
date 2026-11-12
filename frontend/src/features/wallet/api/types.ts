/**
 * Wallet API types — PINNED contract (backend Wallet module, verified against the
 * backend source 2026-11; schema.d.ts does not carry these routes yet). When the
 * schema is regenerated, reconcile via the intersection in `wallet-api.ts`.
 *
 * Wire conventions (backend WalletDtos.cs):
 * - Request bodies carry amounts as decimal STRINGS (ADR-0005).
 * - Responses carry amounts as JSON NUMBERS ("exact decimals, scale-normalized
 *   by the API's serializer") — unlike the trading module, which is all-strings.
 * - Status strings are PASCALCASE on the wire (DepositStatus.ToString() /
 *   WithdrawalStatus.ToString()): "Pending", "Confirmed", "Credited",
 *   "PendingReview", "AwaitingSecondApproval", "Approved", "Broadcasting",
 *   "Rejected".
 * - Timestamps are ISO-8601 strings.
 */

/** One asset enabled on a network (part of GET /api/wallet/networks). */
export type WalletNetworkAsset = {
  assetCode: string
  minWithdraw: number
  withdrawFee: number
  confirmations: number
  depositEnabled: boolean
  withdrawEnabled: boolean
}

/** GET /api/wallet/networks entry. */
export type WalletNetwork = {
  code: string
  name: string
  assets: WalletNetworkAsset[]
}

/** GET /api/wallet/deposit-addresses?network= — created on first call. */
export type WalletDepositAddress = {
  network: string
  address: string
  memo: string | null
}

/** Deposit status wire vocabulary (PascalCase). */
export type DepositStatus = 'Pending' | 'Confirmed' | 'Credited'

/** GET /api/wallet/deposits entry (also the 201 body of POST …/deposits/simulate). */
export type WalletDeposit = {
  id: string
  network: string
  assetCode: string
  amount: number
  txHash: string
  confirmations: number
  required: number
  status: DepositStatus | string
  detectedAt: string
  creditedAt: string | null
}

/** Withdrawal status wire vocabulary (PascalCase). */
export type WithdrawalStatus =
  | 'PendingReview'
  | 'AwaitingSecondApproval'
  | 'Approved'
  | 'Broadcasting'
  | 'Confirmed'
  | 'Rejected'

/** GET/POST /api/wallet/withdrawals entry. */
export type WalletWithdrawal = {
  id: string
  network: string
  assetCode: string
  amount: number
  fee: number
  address: string
  memo: string | null
  amountUsd: number
  status: WithdrawalStatus | string
  requiredApprovals: number
  firstApprovedBy: string | null
  secondApprovedBy: string | null
  txHash: string | null
  createdAt: string
  broadcastAt: string | null
  confirmedAt: string | null
  rejectedAt: string | null
  rejectionReason: string | null
}

/** POST /api/wallet/withdrawals request (amount is a string per ADR-0005). */
export type CreateWithdrawalRequest = {
  network: string
  assetCode: string
  amount: string
  address: string
  memo?: string | null
}

/** POST /api/wallet/deposits/simulate request (dev-only route). */
export type SimulateDepositRequest = {
  network: string
  assetCode: string
  amount: string
}

/**
 * Pinned OpenAPI path additions for the wallet routes (subset used by this
 * feature; error problem-details shapes are handled generically by unwrap).
 */
export type WalletPinnedPaths = {
  '/api/wallet/networks': {
    get: {
      responses: {
        200: { content: { 'application/json': WalletNetwork[] } }
      }
    }
  }
  '/api/wallet/deposit-addresses': {
    get: {
      parameters: { query: { network: string } }
      responses: {
        200: { content: { 'application/json': WalletDepositAddress } }
      }
    }
  }
  '/api/wallet/deposits': {
    get: {
      parameters: { query: { status?: string } }
      responses: {
        200: { content: { 'application/json': WalletDeposit[] } }
      }
    }
  }
  '/api/wallet/deposits/simulate': {
    post: {
      requestBody: { content: { 'application/json': SimulateDepositRequest } }
      responses: {
        201: { content: { 'application/json': WalletDeposit } }
      }
    }
  }
  '/api/wallet/withdrawals': {
    get: {
      parameters: { query: { status?: string } }
      responses: {
        200: { content: { 'application/json': WalletWithdrawal[] } }
      }
    }
    post: {
      requestBody: { content: { 'application/json': CreateWithdrawalRequest } }
      responses: {
        201: { content: { 'application/json': WalletWithdrawal } }
      }
    }
  }
}
