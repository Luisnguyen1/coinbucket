import { Check, Copy, FlaskConical, Info, TriangleAlert } from 'lucide-react'
import { useEffect, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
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
 * Deposit section for one network: address (quiet mono field + copy with
 * inline feedback, memo callout when present), the how-to as an icon-led info
 * callout and the dev-only simulated-deposit generator. Rendered inside the
 * wallet operations card (no chrome of its own — no nested cards). Deposits
 * created here confirm live via the 5s-polled history list.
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
          toast.error((code && walletErrorKey(code) && t(walletErrorKey(code)!)) ?? error.message)
        },
      },
    )
  }

  return (
    <section
      className="flex flex-col gap-4"
      aria-label={t('wallet.deposit.title', { network: network.name })}
    >
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-base font-semibold">
          {t('wallet.deposit.title', { network: network.name })}
        </h2>
        <Badge variant="secondary" className="gap-1">
          {t('wallet.deposit.confirmations', { count: network.assets[0]?.confirmations ?? 1 })}
        </Badge>
      </div>

      {address.isError ? (
        <p className="text-sm text-destructive">{t('wallet.deposit.addressError')}</p>
      ) : address.data ? (
        <div className="flex flex-col gap-3">
          <Label>{t('wallet.deposit.addressLabel')}</Label>
          <div className="flex items-stretch gap-2">
            <code className="min-w-0 flex-1 overflow-x-auto rounded-md border bg-muted/40 px-3 py-2.5 font-mono text-[13px] leading-relaxed break-all whitespace-nowrap">
              {address.data.address}
            </code>
            <CopyAddressButton value={address.data.address} />
          </div>
          {address.data.memo && (
            <div className="flex items-start gap-2.5 rounded-lg border bg-warning/10 px-3 py-2.5 text-sm [&>svg]:mt-0.5 [&>svg]:size-4 [&>svg]:shrink-0 [&>svg]:text-warning">
              <TriangleAlert aria-hidden />
              <p>{t('wallet.deposit.memoNote', { memo: address.data.memo })}</p>
            </div>
          )}
          <div className="flex items-start gap-2.5 rounded-lg border px-3 py-2.5 text-sm text-muted-foreground [&>svg]:mt-0.5 [&>svg]:size-4 [&>svg]:shrink-0 [&>svg]:text-info">
            <Info aria-hidden />
            <p className="leading-relaxed">
              {t('wallet.deposit.howTo', { network: network.name })}
            </p>
          </div>
        </div>
      ) : (
        <div className="flex flex-col gap-2">
          <Skeleton className="h-4 w-24" />
          <Skeleton className="skeleton-shimmer h-11 w-full" />
        </div>
      )}

      <div className="rounded-lg border border-dashed p-3">
        <p className="flex items-center gap-1.5 text-xs font-medium">
          <FlaskConical aria-hidden className="size-3.5 text-muted-foreground" />
          {t('wallet.deposit.simulateTitle')}
        </p>
        <p className="mt-0.5 text-xs text-muted-foreground">{t('wallet.deposit.simulateHint')}</p>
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
    </section>
  )
}

/** Copy affordance with inline "Copied" feedback (icon + label for two seconds). */
function CopyAddressButton({ value }: { value: string }) {
  const { t } = useTranslation()
  const [copied, setCopied] = useState(false)

  useEffect(() => {
    if (!copied) return
    const timer = window.setTimeout(() => setCopied(false), 2_000)
    return () => window.clearTimeout(timer)
  }, [copied])

  return (
    <Button
      type="button"
      variant={copied ? 'secondary' : 'outline'}
      aria-label={t('wallet.deposit.copy')}
      onClick={() => {
        void navigator.clipboard.writeText(value)
        setCopied(true)
        toast.success(t('wallet.deposit.copiedToast'))
      }}
    >
      {copied ? (
        <>
          <Check aria-hidden className="size-4 text-up" />
          {t('wallet.deposit.copied')}
        </>
      ) : (
        <>
          <Copy aria-hidden className="size-4" />
          {t('wallet.deposit.copy')}
        </>
      )}
    </Button>
  )
}
