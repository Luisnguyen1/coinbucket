import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { Skeleton } from '@/components/ui/skeleton'
import { ApiError } from '@/lib/api/client'

import type { WalletNetwork } from '../api/types'
import { useDepositAddress, useSimulateDeposit, walletErrorKey } from '../hooks/use-wallet-queries'

/**
 * Deposit panel for one network: address (mono + copy, memo note when present),
 * how-to steps and the dev-only simulated-deposit generator. Deposits created
 * here confirm live via the 5s-polled history list.
 */
export function DepositPanel({ network }: { network: WalletNetwork }) {
  const { t } = useTranslation()
  const address = useDepositAddress(network.code, true)
  const simulate = useSimulateDeposit()

  const depositable = network.assets.filter((a) => a.depositEnabled)
  const [simAsset, setSimAsset] = useState(depositable[0]?.assetCode ?? '')
  const [simAmount, setSimAmount] = useState('0.01')

  const submitSimulated = () => {
    if (!simAsset || !simAmount.trim()) return
    simulate.mutate(
      { network: network.code, assetCode: simAsset, amount: simAmount.trim() },
      {
        onSuccess: () => toast.success(t('wallet.deposit.simulatedToast')),
        onError: (error) => {
          const code = error instanceof ApiError ? error.problem?.code : undefined
          toast.error(
            (code && walletErrorKey(code) && t(walletErrorKey(code)!)) ?? error.message,
          )
        },
      },
    )
  }

  return (
    <Card>
      <CardHeader className="flex-row items-center justify-between">
        <CardTitle>{t('wallet.deposit.title', { network: network.name })}</CardTitle>
        <Badge variant="secondary" className="gap-1">
          {t('wallet.deposit.confirmations', { count: network.assets[0]?.confirmations ?? 1 })}
        </Badge>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        {address.isError ? (
          <p className="text-sm text-destructive">{t('wallet.deposit.addressError')}</p>
        ) : address.data ? (
          <div className="flex flex-col gap-2">
            <Label>{t('wallet.deposit.addressLabel')}</Label>
            <div className="flex items-center gap-2">
              <code className="min-w-0 flex-1 overflow-x-auto rounded-md border bg-muted/50 px-3 py-2 font-mono text-sm break-all whitespace-nowrap">
                {address.data.address}
              </code>
              <Button
                variant="outline"
                size="sm"
                onClick={() => {
                  void navigator.clipboard.writeText(address.data.address)
                  toast.success(t('wallet.deposit.copiedToast'))
                }}
              >
                {t('wallet.deposit.copy')}
              </Button>
            </div>
            {address.data.memo && (
              <p className="text-sm text-muted-foreground">
                {t('wallet.deposit.memoNote', { memo: address.data.memo })}
              </p>
            )}
            <p className="text-xs leading-relaxed text-muted-foreground">
              {t('wallet.deposit.howTo', { network: network.name })}
            </p>
          </div>
        ) : (
          <div className="flex flex-col gap-2">
            <Skeleton className="h-4 w-24" />
            <Skeleton className="h-10 w-full" />
          </div>
        )}

        <div className="rounded-lg border border-dashed p-3">
          <p className="text-xs font-medium">{t('wallet.deposit.simulateTitle')}</p>
          <p className="mt-0.5 text-xs text-muted-foreground">
            {t('wallet.deposit.simulateHint')}
          </p>
          <div className="mt-2 flex flex-wrap items-center gap-2">
            <Select value={simAsset} onValueChange={setSimAsset}>
              <SelectTrigger className="w-28" aria-label={t('wallet.deposit.assetLabel')}>
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {depositable.map((asset) => (
                  <SelectItem key={asset.assetCode} value={asset.assetCode}>
                    {asset.assetCode}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
            <Input
              className="w-32"
              inputMode="decimal"
              value={simAmount}
              onChange={(e) => setSimAmount(e.target.value)}
              aria-label={t('wallet.deposit.amountLabel')}
            />
            <Button
              size="sm"
              variant="secondary"
              disabled={!simAsset || !simAmount.trim() || simulate.isPending}
              onClick={submitSimulated}
            >
              {simulate.isPending
                ? t('wallet.deposit.simulating')
                : t('wallet.deposit.simulateAction')}
            </Button>
          </div>
        </div>
      </CardContent>
    </Card>
  )
}
