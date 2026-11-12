import { useTranslation } from 'react-i18next'
import { ExternalLink } from 'lucide-react'

import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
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

/** Crypto amounts: up to 8dp, grouped, tabular. */
function fmtAmount(value: number): string {
  return new Intl.NumberFormat('en-US', { maximumFractionDigits: 8 }).format(value)
}

/** 0xabc…def with a copy affordance; short hashes stay whole. */
function truncateHash(hash: string): string {
  return hash.length > 14 ? `${hash.slice(0, 8)}…${hash.slice(-6)}` : hash
}

/**
 * Deposit + withdrawal history with status chips (incl. review states),
 * truncated tx hashes with copy + explorer links, and confirmation progress
 * for pending deposits. Both lists poll every 5s.
 */
export function TransferHistory() {
  const { t } = useTranslation()
  const deposits = useDeposits(true)
  const withdrawals = useWithdrawals(true)

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t('wallet.history.title')}</CardTitle>
      </CardHeader>
      <CardContent>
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
      </CardContent>
    </Card>
  )
}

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
  if (isError) {
    return <p className="py-8 text-center text-sm text-destructive">{error}</p>
  }
  if (isLoading) {
    return (
      <div className="flex flex-col gap-2">
        {Array.from({ length: 3 }, (_, i) => (
          <Skeleton key={i} className="h-10 w-full" />
        ))}
      </div>
    )
  }
  if (count === 0) {
    return <p className="py-8 text-center text-sm text-muted-foreground">{t(emptyKey)}</p>
  }
  return (
    <div className="overflow-x-auto">
      <Table>
        <TableHeader>
          <TableRow>
            {headers.map((h) => (
              <TableHead key={h}>{h}</TableHead>
            ))}
          </TableRow>
        </TableHeader>
        <TableBody>{children}</TableBody>
      </Table>
    </div>
  )
}

function DepositRow({ deposit }: { deposit: WalletDeposit }) {
  const { t } = useTranslation()
  const fmt = useFormat()
  const pending = deposit.status === 'Pending'
  return (
    <TableRow>
      <TableCell className="whitespace-nowrap text-muted-foreground tabular-nums">
        {fmt.dateTime(deposit.detectedAt)}
      </TableCell>
      <TableCell className="font-medium">{deposit.assetCode}</TableCell>
      <TableCell className="text-muted-foreground">{deposit.network}</TableCell>
      <TableCell className="tabular-nums">{fmtAmount(deposit.amount)}</TableCell>
      <TableCell className="tabular-nums">
        {pending ? (
          t('wallet.history.confirmations', {
            current: deposit.confirmations,
            required: deposit.required,
          })
        ) : (
          <span className="text-muted-foreground">{t('wallet.history.done')}</span>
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
    <TableRow>
      <TableCell className="whitespace-nowrap text-muted-foreground tabular-nums">
        {fmt.dateTime(withdrawal.createdAt)}
      </TableCell>
      <TableCell className="font-medium">{withdrawal.assetCode}</TableCell>
      <TableCell className="text-muted-foreground">{withdrawal.network}</TableCell>
      <TableCell className="tabular-nums">{fmtAmount(withdrawal.amount)}</TableCell>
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
          <span className="text-muted-foreground">—</span>
        )}
      </TableCell>
    </TableRow>
  )
}

function TxCell({ network, txHash }: { network: string; txHash: string }) {
  const { t } = useTranslation()
  const url = explorerTxUrl(network, txHash)
  return (
    <div className="flex items-center gap-1">
      <code className="font-mono text-xs whitespace-nowrap">{truncateHash(txHash)}</code>
      <Button
        type="button"
        variant="ghost"
        size="sm"
        className="size-7 p-0"
        aria-label={t('wallet.history.copyTx')}
        onClick={() => void navigator.clipboard.writeText(txHash)}
      >
        <span aria-hidden className="font-mono text-xs">
          ⧉
        </span>
      </Button>
      {url && (
        <a
          href={url}
          target="_blank"
          rel="noreferrer"
          className="inline-flex size-7 items-center justify-center rounded-md text-muted-foreground transition-colors hover:bg-accent hover:text-foreground"
          aria-label={t('wallet.history.viewOnExplorer')}
        >
          <ExternalLink aria-hidden className="size-3.5" />
        </a>
      )}
    </div>
  )
}
