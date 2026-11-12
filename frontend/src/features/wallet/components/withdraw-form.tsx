import { useMemo, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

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
import { ApiError } from '@/lib/api/client'

import type { WalletNetwork, WalletNetworkAsset } from '../api/types'
import { useCreateWithdrawal, walletErrorKey } from '../hooks/use-wallet-queries'
import { checkWithdrawAmount, isValidAddress, maxWithdrawable, totalDeduction } from '../lib/validation'

/** Minimal balance shape (structural — matches trading's AssetBalanceDto). */
export type WalletBalanceView = { assetCode: string; available: string }

/**
 * Withdraw form for one network: asset select filtered by withdrawEnabled,
 * address validation per network shape, fee + max math (fee is charged on top),
 * optional memo, KYC/limit/server errors mapped to friendly copy.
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
  const create = useCreateWithdrawal(() => {
    toast.success(t('wallet.withdraw.createdToast'))
    setAmount('')
    setAddress('')
    setMemo('')
  })

  const withdrawable = useMemo(
    () => network.assets.filter((a) => a.withdrawEnabled),
    [network.assets],
  )
  const [assetCode, setAssetCode] = useState(withdrawable[0]?.assetCode ?? '')
  const asset: WalletNetworkAsset | undefined = withdrawable.find((a) => a.assetCode === assetCode)

  const [amount, setAmount] = useState('')
  const [address, setAddress] = useState('')
  const [memo, setMemo] = useState('')
  const [touched, setTouched] = useState(false)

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

  const submit = () => {
    setTouched(true)
    if (!asset || !canSubmit) return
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

  const amountError = touched && !amountCheck.ok ? amountErrorMessage(t, amountCheck.reason) : ''
  const addressError =
    touched && address.trim() !== '' && !addressOk ? t('wallet.withdraw.addressInvalid') : ''

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t('wallet.withdraw.title', { network: network.name })}</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        {withdrawable.length === 0 ? (
          <p className="text-sm text-muted-foreground">{t('wallet.withdraw.noAssets')}</p>
        ) : (
          <>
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
              <div className="flex items-baseline justify-between">
                <Label htmlFor="withdraw-amount">{t('wallet.withdraw.amountLabel')}</Label>
                <button
                  type="button"
                  className="text-xs text-link hover:underline"
                  onClick={() => asset && setAmount(maxWithdrawable(available, asset.withdrawFee))}
                >
                  {t('wallet.withdraw.max')}
                </button>
              </div>
              <Input
                id="withdraw-amount"
                inputMode="decimal"
                placeholder="0.00"
                value={amount}
                onChange={(e) => setAmount(e.target.value)}
                onBlur={() => setTouched(true)}
                aria-invalid={Boolean(amountError)}
              />
              {asset && (
                <p className="text-xs text-muted-foreground">
                  {t('wallet.withdraw.balance')}: <span className="tabular-nums">{available}</span>{' '}
                  {asset.assetCode} · {t('wallet.withdraw.fee')}:{' '}
                  <span className="tabular-nums">{asset.withdrawFee}</span> {asset.assetCode} ·{' '}
                  {t('wallet.withdraw.min')}:{' '}
                  <span className="tabular-nums">{asset.minWithdraw}</span> {asset.assetCode}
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
                <span className="text-muted-foreground">
                  ({t('wallet.withdraw.memoOptional')})
                </span>
              </Label>
              <Input
                id="withdraw-memo"
                value={memo}
                onChange={(e) => setMemo(e.target.value)}
                autoComplete="off"
              />
            </div>

            {amount.trim() !== '' && asset && (
              <p className="text-sm text-muted-foreground">
                {t('wallet.withdraw.totalDeduction')}:{' '}
                <span className="font-medium tabular-nums text-foreground">
                  {totalDeduction(amount, asset.withdrawFee)} {asset.assetCode}
                </span>
              </p>
            )}

            <Button onClick={submit} disabled={!canSubmit}>
              {create.isPending ? t('wallet.withdraw.submitting') : t('wallet.withdraw.submit')}
            </Button>
          </>
        )}
      </CardContent>
    </Card>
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
