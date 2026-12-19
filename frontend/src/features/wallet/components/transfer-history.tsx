import { ArrowDownToLine, ArrowUpFromLine, Check, Copy, ExternalLink } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'

import { Button } from '@/components/ui/button'
import { Skeleton } from '@/components/ui/skeleton'
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from '@/components/ui/table'
import { Tabs, TabsContent, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { useFormat } from '@/lib/format'

import type { WalletDeposit, WalletWithdrawal } from '../api/types'
import { useDeposits, useWithdrawals } from '../hooks/use-wallet-queries'
import { DepositStatusChip, WithdrawalStatusChip, explorerTxUrl } from './status-chip'

/** Client-side page size — the API returns the full history. */
const PAGE_SIZE = 8

/** Crypto amounts: up to 8dp, grouped, tabular. */
function fmtAmount(value: number): string {
  return new Intl.NumberFormat('en-US', { maximumFractionDigits: 8 }).format(value)
}

/** 0xabc…def with a copy affordance; short hashes stay whole. */
function truncateHash(hash: string): string {
  return hash.length > 14 ? `${hash.slice(0, 8)}…${hash.slice(-6)}` : hash
}

/**
 * Deposit + withdrawal history: direction arrows, status chips with glyphs,
 * truncated tx hashes with copy + explorer links, confirmation progress for
 * pending deposits and client-side pagination. Both lists poll every 5s.
 * Rendered inside the wallet operations card (no chrome of its own).
 */
export function TransferHistory() {
  const { t } = useTranslation()
  const deposits = useDeposits(true)
  const withdrawals = useWithdrawals(true)

  return (
    <Tabs defaultValue="deposits">
      <TabsList className="mb-3">
        <TabsTrigger value="deposits">{t('wallet.history.tabDeposits')}</TabsTrigger>
        <TabsTrigger value="withdrawals">{t('wallet.history.tabWithdrawals')}</TabsTrigger>
      </TabsList>

      <TabsContent value="deposits">
        <HistoryTableState
          isError={deposits.isError}
          error={deposits.error?.message}
          isLoading={deposits.isLoading}
          count={deposits.data?.length ?? 0}
          emptyKey="wallet.history.emptyDeposits"
          headers={[
            t('wallet.history.colTime'),
            t('wallet.history.colAsset'),
            t('wallet.history.colNetwork'),
            t('wallet.history.colAmount'),
            t('wallet.history.colConfirmations'),
            t('wallet.history.colStatus'),
            t('wallet.history.colTx'),
          ]}
        >
          {(deposits.data ?? []).map((d) => (
            <DepositRow key={d.id} deposit={d} />
          ))}
        </HistoryTableState>
      </TabsContent>

      <TabsContent value="withdrawals">
        <HistoryTableState
          isError={withdrawals.isError}
          error={withdrawals.error?.message}
          isLoading={withdrawals.isLoading}
          count={withdrawals.data?.length ?? 0}
          emptyKey="wallet.history.emptyWithdrawals"
          headers={[
            t('wallet.history.colTime'),
            t('wallet.history.colAsset'),
            t('wallet.history.colNetwork'),
            t('wallet.history.colAmount'),
            t('wallet.history.colStatus'),
            t('wallet.history.colTx'),
          ]}
        >
          {(withdrawals.data ?? []).map((w) => (
            <WithdrawalRow key={w.id} withdrawal={w} />
          ))}
        </HistoryTableState>
      </TabsContent>
    </Tabs>
  )
}

/** Rows are paged after mapping so the page count stays honest to filtered data. */
function HistoryTableState({
  isError,
  error,
  isLoading,
  count,
  emptyKey,
  headers,
  children,
}: {
  isError: boolean
  error: string | undefined
  isLoading: boolean
  count: number
  emptyKey: 'wallet.history.emptyDeposits' | 'wallet.history.emptyWithdrawals'
  headers: string[]
  children: React.ReactNode
}) {
  const { t } = useTranslation()
  const [page, setPage] = useState(1)
  const totalPages = Math.max(1, Math.ceil(count / PAGE_SIZE))
  const safePage = Math.min(page, totalPages)

  // A live poll can grow the list; keep the view pinned inside the new range.
  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- clamp page when data shrinks
    if (page > totalPages) setPage(totalPages)
  }, [page, totalPages])

  if (isError) {
    return <p className="py-8 text-center text-sm text-destructive">{error}</p>
  }
  if (isLoading) {
    return (
      <div className="flex flex-col gap-2">
        {Array.from({ length: 3 }, (_, i) => (
          <Skeleton key={i} className="skeleton-shimmer h-10 w-full" />
        ))}
      </div>
    )
  }
  if (count === 0) {
    return <p className="py-8 text-center text-sm text-muted-foreground">{t(emptyKey)}</p>
  }

  const rows = Array.isArray(children) ? children : [children]
  const start = (safePage - 1) * PAGE_SIZE

  return (
    <div className="flex flex-col gap-3">
      <div className="overflow-x-auto">
        <Table>
          <TableHeader>
            <TableRow>
              {headers.map((h) => (
                <TableHead key={h}>{h}</TableHead>
              ))}
            </TableRow>
          </TableHeader>
          <TableBody>{rows.slice(start, start + PAGE_SIZE)}</TableBody>
        </Table>
      </div>
      {totalPages > 1 && (
        <div className="flex items-center justify-between gap-4 text-sm text-muted-foreground">
          <span className="tabular-nums">
            {t('wallet.history.pageOf', { page: safePage, total: totalPages })}
          </span>
          <div className="flex items-center gap-2">
            <Button
              variant="outline"
              size="sm"
              disabled={safePage <= 1}
              onClick={() => setPage(Math.max(1, safePage - 1))}
            >
              {t('wallet.history.prevPage')}
            </Button>
            <Button
              variant="outline"
              size="sm"
              disabled={safePage >= totalPages}
              onClick={() => setPage(Math.min(totalPages, safePage + 1))}
            >
              {t('wallet.history.nextPage')}
            </Button>
          </div>
        </div>
      )}
    </div>
  )
}

function DepositRow({ deposit }: { deposit: WalletDeposit }) {
  const { t } = useTranslation()
  const fmt = useFormat()
  const pending = deposit.status === 'Pending'
  const progress = Math.min(100, (deposit.confirmations / Math.max(1, deposit.required)) * 100)
  return (
    <TableRow className="transition-colors hover:bg-accent/40">
      <TableCell className="whitespace-nowrap text-muted-foreground tabular-nums">
        {fmt.dateTime(deposit.detectedAt)}
      </TableCell>
      <TableCell className="font-medium">{deposit.assetCode}</TableCell>
      <TableCell className="text-muted-foreground">{deposit.network}</TableCell>
      <TableCell>
        <span className="flex items-center gap-1.5 tabular-nums">
          <ArrowDownToLine aria-hidden className="size-3.5 shrink-0 text-up" />
          <span className="text-up">{fmtAmount(deposit.amount)}</span>
        </span>
      </TableCell>
      <TableCell>
        {pending ? (
          <div className="flex min-w-16 flex-col gap-1">
            <span className="text-xs tabular-nums">
              {t('wallet.history.confirmations', {
                current: deposit.confirmations,
                required: deposit.required,
              })}
            </span>
            <span aria-hidden className="h-1 w-full overflow-hidden rounded-full bg-muted">
              <span
                className="block h-full rounded-full bg-primary transition-colors duration-500"
                style={{ width: `${progress}%` }}
              />
            </span>
          </div>
        ) : (
          <span className="inline-flex items-center gap-1 text-muted-foreground">
            <Check aria-hidden className="size-3.5 text-up" />
            {t('wallet.history.done')}
          </span>
        )}
      </TableCell>
      <TableCell>
        <DepositStatusChip status={deposit.status} />
      </TableCell>
      <TableCell>
        <TxCell network={deposit.network} txHash={deposit.txHash} />
      </TableCell>
    </TableRow>
  )
}

function WithdrawalRow({ withdrawal }: { withdrawal: WalletWithdrawal }) {
  const fmt = useFormat()
  return (
    <TableRow className="transition-colors hover:bg-accent/40">
      <TableCell className="whitespace-nowrap text-muted-foreground tabular-nums">
        {fmt.dateTime(withdrawal.createdAt)}
      </TableCell>
      <TableCell className="font-medium">{withdrawal.assetCode}</TableCell>
      <TableCell className="text-muted-foreground">{withdrawal.network}</TableCell>
      <TableCell>
        <span className="flex items-center gap-1.5 tabular-nums">
          <ArrowUpFromLine aria-hidden className="size-3.5 shrink-0 text-down" />
          <span className="text-down">{fmtAmount(withdrawal.amount)}</span>
        </span>
      </TableCell>
      <TableCell>
        <div className="flex flex-col gap-0.5">
          <WithdrawalStatusChip status={withdrawal.status} />
          {withdrawal.rejectionReason && (
            <span className="max-w-48 truncate text-xs text-down" title={withdrawal.rejectionReason}>
              {withdrawal.rejectionReason}
            </span>
          )}
        </div>
      </TableCell>
      <TableCell>
        {withdrawal.txHash ? (
          <TxCell network={withdrawal.network} txHash={withdrawal.txHash} />
        ) : (
          <span className="text-muted-foreground">Chưa có</span>
        )}
      </TableCell>
    </TableRow>
  )
}

function TxCell({ network, txHash }: { network: string; txHash: string }) {
  const { t } = useTranslation()
  const [copied, setCopied] = useState(false)
  const url = explorerTxUrl(network, txHash)

  useEffect(() => {
    if (!copied) return
    const timer = window.setTimeout(() => setCopied(false), 2_000)
    return () => window.clearTimeout(timer)
  }, [copied])

  return (
    <div className="flex items-center gap-1">
      <code className="font-mono text-xs whitespace-nowrap">{truncateHash(txHash)}</code>
      <Button
        type="button"
        variant="ghost"
        size="icon"
        className="size-7"
        aria-label={t('wallet.history.copyTx')}
        onClick={() => {
          void navigator.clipboard.writeText(txHash)
          setCopied(true)
        }}
      >
        {copied ? (
          <Check aria-hidden className="size-3.5 text-up" />
        ) : (
          <Copy aria-hidden className="size-3.5" />
        )}
      </Button>
      {url && (
        <a
          href={url}
          target="_blank"
          rel="noreferrer"
          className="inline-flex size-7 items-center justify-center rounded-md text-muted-foreground transition-colors hover:bg-accent hover:text-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 focus-visible:outline-none"
          aria-label={t('wallet.history.viewOnExplorer')}
        >
          <ExternalLink aria-hidden className="size-3.5" />
        </a>
      )}
    </div>
  )
}
