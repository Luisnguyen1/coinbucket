import Decimal from 'decimal.js'

/**
 * Wallet validation + money math. Every wire amount that arrives as a string
 * (request side) goes through decimal.js; response amounts are JSON numbers and
 * are converted via String(n) before parsing — never float math.
 */

Decimal.set({ precision: 40, rounding: Decimal.ROUND_FLOOR })

/** Parses a user-entered decimal string ("0.001"); null when empty/invalid/non-positive-ish. */
export function dec(value: string | number | null | undefined): Decimal | null {
  if (value === null || value === undefined || value === '') return null
  try {
    const d = new Decimal(value)
    return d.isFinite() ? d : null
  } catch {
    return null
  }
}

/**
 * Address shape per network code. Mirrors the simulated custody provider's
 * generated addresses (HMAC-derived, network-prefixed):
 * - BTC  → Bech32 `bc1…` (also accept legacy 1/3 for real-world tolerance)
 * - ETH  → EVM `0x` + 40 hex (BSC shares the EVM format)
 * - TRON → Base58Check `T` + 33 chars
 * Unknown networks: any non-empty address 20–128 chars.
 */
export function isValidAddress(network: string, address: string): boolean {
  const trimmed = address.trim()
  if (!trimmed) return false
  switch (network.toUpperCase()) {
    case 'BTC':
      return /^(bc1[a-z0-9]{25,62}|[13][a-km-zA-HJ-NP-Z1-9]{25,34})$/i.test(trimmed)
    case 'ETH':
    case 'BSC':
      return /^0[xX][a-fA-F0-9]{40}$/.test(trimmed)
    case 'TRON':
      return /^T[1-9A-HJ-NP-Za-km-z]{33}$/.test(trimmed)
    default:
      return trimmed.length >= 20 && trimmed.length <= 128
  }
}

export type WithdrawAmountCheck =
  | { ok: true }
  | { ok: false; reason: 'empty' | 'invalid' | 'belowMin' | 'insufficient' }

/**
 * Validates the withdrawal amount against the network minimum and the
 * spendable balance. The fee is charged ON TOP of the amount
 * (Withdrawal.TotalDeduction = amount + fee), so the max withdrawable amount is
 * `available - fee`, floored to zero when the balance cannot even cover the fee.
 */
export function checkWithdrawAmount(input: {
  amount: string
  minWithdraw: number
  withdrawFee: number
  available: number
}): WithdrawAmountCheck {
  const amount = dec(input.amount)
  if (input.amount.trim() === '') return { ok: false, reason: 'empty' }
  if (amount === null || !amount.gt(0)) return { ok: false, reason: 'invalid' }

  const min = dec(input.minWithdraw)
  if (min !== null && amount.lt(min)) return { ok: false, reason: 'belowMin' }

  const fee = dec(input.withdrawFee) ?? new Decimal(0)
  const available = dec(input.available)
  if (available !== null && amount.plus(fee).gt(available)) {
    return { ok: false, reason: 'insufficient' }
  }
  return { ok: true }
}

/**
 * MAX button amount: everything spendable after the network fee
 * (floor at 0 — a balance smaller than the fee cannot withdraw).
 */
export function maxWithdrawable(available: number, withdrawFee: number): string {
  const balance = dec(available)
  const fee = dec(withdrawFee)
  if (balance === null) return ''
  const max = balance.minus(fee ?? new Decimal(0))
  if (max.lte(0)) return '0'
  // 8 dp keeps the string inside the backend's numeric(38,18) comfort zone.
  return max.toDecimalPlaces(8, Decimal.ROUND_FLOOR).toFixed()
}

/** amount + fee as a display string (decimal.js, never float). */
export function totalDeduction(amount: string, withdrawFee: number): string {
  const a = dec(amount)
  const fee = dec(withdrawFee)
  if (a === null || fee === null) return ''
  return a.plus(fee).toFixed()
}
