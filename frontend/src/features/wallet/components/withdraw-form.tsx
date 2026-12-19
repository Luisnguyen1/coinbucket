import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from '@/components/ui/alert-dialog'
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
import { ApiError } from '@/lib/api/client'

import type { WalletNetwork, WalletNetworkAsset } from '../api/types'
import { useCreateWithdrawal, walletErrorKey } from '../hooks/use-wallet-queries'
import { checkWithdrawAmount, isValidAddress, maxWithdrawable, totalDeduction } from '../lib/validation'

/** Minimal balance shape (structural — matches trading's AssetBalanceDto). */
export type WalletBalanceView = { assetCode: string; available: string }

/**
 * Withdraw section for one network: asset select filtered by withdrawEnabled,
 * address validation per network shape, fee + max math (fee is charged on top),
 * optional memo, a receive/fee breakdown and a review dialog before the request.
 * KYC/limit/server errors map to friendly copy. Rendered inside the wallet
 * operations card (no chrome of its own).
 */
export function WithdrawForm({
  network,
  balances,
}: {
  network: WalletNetwork
  /** Live trading balances (available) for the max button and pre-validation. */
  balances: WalletBalanceView[] | undefined
}) {
  const { t } = useTranslation()
  const [amount, setAmount] = useState('')
  const [address, setAddress] = useState('')
  const [memo, setMemo] = useState('')
  const [touched, setTouched] = useState(false)
  const [confirmOpen, setConfirmOpen] = useState(false)

  const create = useCreateWithdrawal(() => {
    toast.success(t('wallet.withdraw.createdToast'))
    setAmount('')
    setAddress('')
    setMemo('')
    setTouched(false)
  })

  const withdrawable = useMemo(
    () => network.assets.filter((a) => a.withdrawEnabled),
    [network.assets],
  )
  const [assetCode, setAssetCode] = useState(withdrawable[0]?.assetCode ?? '')
  const asset: WalletNetworkAsset | undefined = withdrawable.find((a) => a.assetCode === assetCode)

  const available = useMemo(() => {
    const entry = balances?.find((b) => b.assetCode === assetCode)
    return entry ? Number(entry.available) : 0
  }, [balances, assetCode])

  const amountCheck = asset
    ? checkWithdrawAmount({
        amount,
        minWithdraw: asset.minWithdraw,
        withdrawFee: asset.withdrawFee,
        available,
      })
    : ({ ok: false, reason: 'empty' } as const)

  const addressOk = isValidAddress(network.code, address)
  const canSubmit =
    !!asset && amountCheck.ok && addressOk && !create.isPending && !memo.trim().startsWith(' ')

  const amountError = touched && !amountCheck.ok ? amountErrorMessage(t, amountCheck.reason) : ''
  const addressError =
    touched && address.trim() !== '' && !addressOk ? t('wallet.withdraw.addressInvalid') : ''

  /** Runs the real mutation; the review dialog only gates the gesture. */
  const submit = () => {
    if (!asset) return
    create.mutate(
      {
        network: network.code,
        assetCode: asset.assetCode,
        amount: amount.trim(),
        address: address.trim(),
        memo: memo.trim() || null,
      },
      {
        onError: (error) => {
          const code = error instanceof ApiError ? error.problem?.code : undefined
          const key = walletErrorKey(code)
          toast.error(key ? t(key) : error.message)
        },
      },
    )
  }

  if (withdrawable.length === 0) {
    return (
      <section aria-label={t('wallet.withdraw.title', { network: network.name })}>
        <h2 className="text-base font-semibold">
          {t('wallet.withdraw.title', { network: network.name })}
        </h2>
        <p className="mt-3 text-sm text-muted-foreground">{t('wallet.withdraw.noAssets')}</p>
      </section>
    )
  }

  const showBreakdown = amount.trim() !== '' && asset && amountCheck.ok

  return (
    <section className="flex flex-col gap-4" aria-label={t('wallet.withdraw.title', { network: network.name })}>
      <h2 className="text-base font-semibold">
        {t('wallet.withdraw.title', { network: network.name })}
      </h2>

      <div className="flex flex-col gap-2">
        <Label htmlFor="withdraw-asset">{t('wallet.withdraw.assetLabel')}</Label>
        <Select value={assetCode} onValueChange={setAssetCode}>
          <SelectTrigger id="withdraw-asset" className="w-full">
            <SelectValue />
          </SelectTrigger>
          <SelectContent>
            {withdrawable.map((a) => (
              <SelectItem key={a.assetCode} value={a.assetCode}>
                {a.assetCode}
              </SelectItem>
            ))}
          </SelectContent>
        </Select>
      </div>

      <div className="flex flex-col gap-2">
        <div className="flex items-center justify-between gap-2">
          <Label htmlFor="withdraw-amount">{t('wallet.withdraw.amountLabel')}</Label>
          {asset && (
            <button
              type="button"
              onClick={() => setAmount(maxWithdrawable(available, asset.withdrawFee))}
              className="inline-flex h-6 cursor-pointer items-center rounded-full bg-secondary px-2.5 text-xs font-medium text-secondary-foreground transition-colors outline-none hover:bg-accent focus-visible:ring-[3px] focus-visible:ring-ring/50"
            >
              {t('wallet.withdraw.max')}
            </button>
          )}
        </div>
        <div className="relative">
          <Input
            id="withdraw-amount"
            inputMode="decimal"
            placeholder="0.00"
            value={amount}
            onChange={(e) => setAmount(e.target.value)}
            onBlur={() => setTouched(true)}
            aria-invalid={Boolean(amountError)}
            className="h-11 pr-16 text-base tabular-nums"
          />
          {asset && (
            <span className="pointer-events-none absolute inset-y-0 right-3 flex items-center text-sm font-medium text-muted-foreground">
              {asset.assetCode}
            </span>
          )}
        </div>
        {asset && (
          <p className="flex flex-wrap gap-x-3 gap-y-0.5 text-xs text-muted-foreground">
            <span>
              {t('wallet.withdraw.balance')}: <span className="tabular-nums">{available}</span>{' '}
              {asset.assetCode}
            </span>
            <span>
              {t('wallet.withdraw.fee')}:{' '}
              <span className="tabular-nums">{asset.withdrawFee}</span> {asset.assetCode}
            </span>
            <span>
              {t('wallet.withdraw.min')}: <span className="tabular-nums">{asset.minWithdraw}</span>{' '}
              {asset.assetCode}
            </span>
          </p>
        )}
        {amountError && (
          <p className="text-xs text-destructive" role="alert">
            {amountError}
          </p>
        )}
      </div>

      <div className="flex flex-col gap-2">
        <Label htmlFor="withdraw-address">{t('wallet.withdraw.addressLabel')}</Label>
        <Input
          id="withdraw-address"
          value={address}
          onChange={(e) => setAddress(e.target.value)}
          onBlur={() => setTouched(true)}
          placeholder={t('wallet.withdraw.addressPlaceholder')}
          aria-invalid={Boolean(addressError)}
          autoComplete="off"
          spellCheck={false}
          className="font-mono text-[13px]"
        />
        {addressError && (
          <p className="text-xs text-destructive" role="alert">
            {addressError}
          </p>
        )}
      </div>

      <div className="flex flex-col gap-2">
        <Label htmlFor="withdraw-memo">
          {t('wallet.withdraw.memoLabel')}{' '}
          <span className="text-muted-foreground">({t('wallet.withdraw.memoOptional')})</span>
        </Label>
        <Input id="withdraw-memo" value={memo} onChange={(e) => setMemo(e.target.value)} autoComplete="off" />
      </div>

      {showBreakdown && asset && (
        <dl className="flex flex-col gap-1.5 rounded-lg border px-3 py-2.5 text-sm">
          <div className="flex items-center justify-between gap-4">
            <dt className="text-muted-foreground">{t('wallet.withdraw.amountLabel')}</dt>
            <dd className="tabular-nums">
              {amount} {asset.assetCode}
            </dd>
          </div>
          <div className="flex items-center justify-between gap-4">
            <dt className="text-muted-foreground">{t('wallet.withdraw.fee')}</dt>
            <dd className="tabular-nums">
              {asset.withdrawFee} {asset.assetCode}
            </dd>
          </div>
          <div className="flex items-center justify-between gap-4">
            <dt className="text-muted-foreground">{t('wallet.withdraw.receive')}</dt>
            <dd className="tabular-nums">
              {amount} {asset.assetCode}
            </dd>
          </div>
          <div className="mt-1 flex items-center justify-between gap-4 border-t pt-2">
            <dt className="font-medium">{t('wallet.withdraw.totalDeduction')}</dt>
            <dd className="font-medium tabular-nums">
              {totalDeduction(amount, asset.withdrawFee)} {asset.assetCode}
            </dd>
          </div>
        </dl>
      )}

      <Button onClick={() => setConfirmOpen(true)} disabled={!canSubmit}>
        {create.isPending ? t('wallet.withdraw.submitting') : t('wallet.withdraw.submit')}
      </Button>

      <AlertDialog
        open={confirmOpen}
        onOpenChange={(open) => {
          setConfirmOpen(open)
          if (open) setTouched(true)
        }}
      >
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('wallet.withdraw.confirmTitle')}</AlertDialogTitle>
            <AlertDialogDescription>
              {t('wallet.withdraw.confirmDescription')}
            </AlertDialogDescription>
          </AlertDialogHeader>
          {asset && (
            <dl className="flex flex-col gap-1.5 rounded-lg border px-3 py-2.5 text-sm">
              <div className="flex items-center justify-between gap-4">
                <dt className="text-muted-foreground">{t('wallet.history.colAsset')}</dt>
                <dd className="font-medium">
                  {asset.assetCode} · {network.name}
                </dd>
              </div>
              <div className="flex items-center justify-between gap-4">
                <dt className="text-muted-foreground">{t('wallet.withdraw.amountLabel')}</dt>
                <dd className="tabular-nums">
                  {amount} {asset.assetCode}
                </dd>
              </div>
              <div className="flex items-center justify-between gap-4">
                <dt className="text-muted-foreground">{t('wallet.withdraw.addressLabel')}</dt>
                <dd className="max-w-56 truncate font-mono text-xs" title={address.trim()}>
                  {address.trim()}
                </dd>
              </div>
              <div className="mt-1 flex items-center justify-between gap-4 border-t pt-2">
                <dt className="font-medium">{t('wallet.withdraw.totalDeduction')}</dt>
                <dd className="font-medium tabular-nums">
                  {totalDeduction(amount, asset.withdrawFee)} {asset.assetCode}
                </dd>
              </div>
            </dl>
          )}
          <AlertDialogFooter>
            <AlertDialogCancel>{t('wallet.withdraw.confirmCancel')}</AlertDialogCancel>
            <AlertDialogAction
              disabled={create.isPending}
              onClick={(event) => {
                event.preventDefault()
                submit()
                setConfirmOpen(false)
              }}
            >
              {create.isPending
                ? t('wallet.withdraw.submitting')
                : t('wallet.withdraw.confirmAction')}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </section>
  )
}

const AMOUNT_ERROR_KEYS = {
  empty: 'wallet.withdraw.amountRequired',
  invalid: 'wallet.withdraw.amountInvalid',
  belowMin: 'wallet.withdraw.belowMin',
  insufficient: 'wallet.withdraw.insufficient',
} as const

function amountErrorMessage(t: (key: (typeof AMOUNT_ERROR_KEYS)[WithdrawAmountReason]) => string, reason: WithdrawAmountReason): string {
  return t(AMOUNT_ERROR_KEYS[reason])
}

type WithdrawAmountReason = 'empty' | 'invalid' | 'belowMin' | 'insufficient'
