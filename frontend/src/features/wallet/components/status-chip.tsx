import { Badge } from '@/components/ui/badge'
import { Check, CircleDot, Loader2, X } from 'lucide-react'
import { useTranslation } from 'react-i18next'

import type { DepositStatus, WithdrawalStatus } from '../api/types'

/**
 * Explorer URL template per network code. The networks endpoint does not expose
 * the backend's BlockExplorerUrlTemplate, so this mirrors the seeded values
 * (WalletDbContext initial migration): mempool.space for BTC (simulated chain),
 * sepolia.etherscan.io for ETH, bscscan, tronscan. Unknown networks get no link.
 */
const EXPLORER_TEMPLATES: Record<string, string> = {
  BTC: 'https://mempool.space/tx/{txHash}',
  ETH: 'https://sepolia.etherscan.io/tx/{txHash}',
  BSC: 'https://bscscan.com/tx/{txHash}',
  TRON: 'https://tronscan.org/#/transaction/{txHash}',
}

/** Explorer link for a tx hash, or null on unknown networks. */
export function explorerTxUrl(network: string, txHash: string): string | null {
  const template = EXPLORER_TEMPLATES[network.toUpperCase()]
  return template ? template.replace('{txHash}', encodeURIComponent(txHash)) : null
}

type ChipTone = 'pending' | 'ok' | 'bad' | 'info'

const TONE_CLASS: Record<ChipTone, string> = {
  // Amber = waiting on people/chain; green = terminal success; red = rejected;
  // blue-ish (secondary) = moving through the pipeline.
  pending: 'border-transparent bg-primary/15 text-primary',
  ok: 'border-transparent bg-up/15 text-up',
  bad: 'border-transparent bg-down/15 text-down',
  info: 'border-transparent bg-secondary text-secondary-foreground',
}

function chipToneFor(status: string): ChipTone {
  switch (status) {
    case 'Credited':
    case 'Confirmed':
      return 'ok'
    case 'Rejected':
      return 'bad'
    case 'Pending':
    case 'PendingReview':
    case 'AwaitingSecondApproval':
      return 'pending'
    case 'Approved':
    case 'Broadcasting':
      return 'info'
    default:
      return 'info'
  }
}

/** Status glyph: spinner while waiting, check on success, x on rejection, dot in-pipeline. */
function ChipGlyph({ tone }: { tone: ChipTone }) {
  switch (tone) {
    case 'pending':
      return <Loader2 aria-hidden className="animate-spin motion-reduce:animate-none" />
    case 'ok':
      return <Check aria-hidden />
    case 'bad':
      return <X aria-hidden />
    case 'info':
      return <CircleDot aria-hidden />
  }
}

const DEPOSIT_KEYS: Record<
  string,
  'wallet.status.pending' | 'wallet.status.confirmed' | 'wallet.status.credited'
> = {
  Pending: 'wallet.status.pending',
  Confirmed: 'wallet.status.confirmed',
  Credited: 'wallet.status.credited',
}

const WITHDRAWAL_KEYS: Record<
  string,
  | 'wallet.status.pendingReview'
  | 'wallet.status.awaitingSecondApproval'
  | 'wallet.status.approved'
  | 'wallet.status.broadcasting'
  | 'wallet.status.confirmed'
  | 'wallet.status.rejected'
> = {
  PendingReview: 'wallet.status.pendingReview',
  AwaitingSecondApproval: 'wallet.status.awaitingSecondApproval',
  Approved: 'wallet.status.approved',
  Broadcasting: 'wallet.status.broadcasting',
  Confirmed: 'wallet.status.confirmed',
  Rejected: 'wallet.status.rejected',
}

export function DepositStatusChip({ status }: { status: DepositStatus | string }) {
  const { t } = useTranslation()
  const key: 'wallet.status.pending' | 'wallet.status.confirmed' | 'wallet.status.credited' =
    DEPOSIT_KEYS[status] ?? 'wallet.status.pending'
  const tone = chipToneFor(status)
  return (
    <Badge className={TONE_CLASS[tone]} title={status}>
      <ChipGlyph tone={tone} />
      {t(key)}
    </Badge>
  )
}

export function WithdrawalStatusChip({ status }: { status: WithdrawalStatus | string }) {
  const { t } = useTranslation()
  const key:
    | 'wallet.status.pendingReview'
    | 'wallet.status.awaitingSecondApproval'
    | 'wallet.status.approved'
    | 'wallet.status.broadcasting'
    | 'wallet.status.confirmed'
    | 'wallet.status.rejected' = WITHDRAWAL_KEYS[status] ?? 'wallet.status.pendingReview'
  const tone = chipToneFor(status)
  return (
    <Badge className={TONE_CLASS[tone]} title={status}>
      <ChipGlyph tone={tone} />
      {t(key)}
    </Badge>
  )
}
