import { ArrowRight, ArrowUpDown, RefreshCw } from 'lucide-react'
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
import { Card, CardContent } from '@/components/ui/card'
import { Label } from '@/components/ui/label'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { Skeleton } from '@/components/ui/skeleton'
import { AssetIcon } from '@/features/wallet/components/asset-icon'
import { useMyAssets, useTradingPairs } from '@/features/trading/hooks/use-trading-queries'
import { ApiError } from '@/lib/api/client'
import { cn } from '@/lib/utils'

import { useConvertQuote, useExecuteConvert, convertErrorKey } from '../hooks/use-convert'
import { isExpired, useNow } from '../lib/expiry'
import { ExpiryRing } from './expiry-ring'

const PERCENT_STEPS = [25, 50, 75, 100] as const

/**
 * /convert — one elegant swap card: From/To blocks with brand-art token
 * selects, big tabular amount fields, a flip button that rotates 180° between
 * them, a quoted rate line with refresh + amber expiry ring, route chips and a
 * review dialog before the single-gesture execute. All quote/expiry/error
 * behavior is unchanged.
 */
export function ConvertPage() {
  const { t } = useTranslation()
  const pairs = useTradingPairs()
  const assets = useMyAssets(true)

  /** Asset universe: everything that appears in a trading pair, with balances attached. */
  const { codes, balances, pairIndex } = useMemo(() => {
    const codeSet = new Set<string>()
    const index = new Map<string, { base: string; quote: string }>()
    for (const pair of pairs.data ?? []) {
      codeSet.add(pair.baseAsset)
      codeSet.add(pair.quoteAsset)
      index.set(pair.symbol, { base: pair.baseAsset, quote: pair.quoteAsset })
    }
    const balanceMap = new Map<string, string>()
    for (const balance of assets.data?.balances ?? []) {
      balanceMap.set(balance.assetCode, balance.available)
    }
    return { codes: [...codeSet].sort(), balances: balanceMap, pairIndex: index }
  }, [pairs.data, assets.data])

  const [fromAsset, setFromAsset] = useState<string>('')
  const [toAsset, setToAsset] = useState<string>('')
  const [amount, setAmount] = useState('')
  const [flipCount, setFlipCount] = useState(0)
  const [confirmOpen, setConfirmOpen] = useState(false)

  // Sensible defaults once the registry loads (first pair = usually BTC/USDT).
  const defaultedFrom = fromAsset || (codes[0] ?? '')
  const defaultedTo = toAsset || (codes.find((c) => c !== defaultedFrom) ?? '')

  const availableFrom = balances.get(defaultedFrom) ?? '0'
  const availableTo = balances.get(defaultedTo) ?? '0'
  const amountValid = amount !== '' && Number.isFinite(Number(amount)) && Number(amount) > 0
  const quoteQuery = useConvertQuote({
    fromAsset: defaultedFrom,
    toAsset: defaultedTo,
    amount,
    enabled:
      pairs.isSuccess &&
      defaultedFrom !== '' &&
      defaultedTo !== '' &&
      defaultedFrom !== defaultedTo &&
      amountValid,
  })

  const now = useNow(quoteQuery.data != null, 500)
  const quote = quoteQuery.data
  const expired = quote != null && isExpired(quote.expiresAt, now)
  const execute = useExecuteConvert()

  const swap = () => {
    setFromAsset(defaultedTo)
    setToAsset(defaultedFrom)
    setFlipCount((c) => c + 1)
  }

  /** BTC → USDT → ETH style chips: walk the route's pair symbols through the registry. */
  const routePath = useMemo(() => {
    if (!quote) return [] as string[]
    const path = [quote.fromAsset]
    for (const symbol of quote.route) {
      const pair = pairIndex.get(symbol)
      if (!pair) return path
      const last = path[path.length - 1]!
      path.push(pair.base === last ? pair.quote : pair.base)
    }
    return path
  }, [quote, pairIndex])

  const setSize = (pct: number) => {
    const available = Number(availableFrom)
    if (!Number.isFinite(available) || available <= 0) return
    setAmount(trim(available * (pct / 100)))
  }

  const onExecute = () => {
    if (!quote || expired) return
    execute.mutate(
      { quoteId: quote.quoteId },
      {
        onSuccess: (result) => {
          toast.success(
            t('convert.successToast', {
              fromAmount: result.fromAmount,
              fromAsset: result.fromAsset,
              toAmount: result.toAmount,
              toAsset: result.toAsset,
            }),
          )
          setAmount('')
          setConfirmOpen(false)
        },
      },
    )
  }

  /** Friendly error text for the quote or execute failure currently on screen. */
  const errorText = (() => {
    const error = execute.error ?? (quoteQuery.isError ? quoteQuery.error : null)
    if (!error) return null
    const code = error instanceof ApiError ? error.problem?.code : undefined
    const key = convertErrorKey(code)
    return key ? t(key) : t('convert.errors.Unknown', { message: error.message })
  })()

  if (pairs.isError) {
    return (
      <p className="py-10 text-center text-sm text-destructive">
        {t('convert.quoteFailed')} {pairs.error.message}
      </p>
    )
  }

  const canConfirm = !!quote && !expired && !execute.isPending && !quoteQuery.isFetching

  return (
    <div className="flex flex-col gap-6">
      <div className="ambient-glow" aria-hidden />
      <div className="enter-up flex flex-col gap-1">
        <h1 className="text-2xl font-semibold tracking-tight">{t('convert.title')}</h1>
        <p className="text-sm text-muted-foreground">{t('convert.subtitle')}</p>
      </div>

      <Card className="enter-up enter-delay-1 mx-auto w-full max-w-lg">
        <CardContent className="flex flex-col gap-1">
          {!pairs.isSuccess ? (
            <div className="grid gap-3 py-2">
              <Skeleton className="skeleton-shimmer h-24 w-full rounded-xl" />
              <Skeleton className="skeleton-shimmer h-24 w-full rounded-xl" />
              <Skeleton className="skeleton-shimmer h-10 w-full" />
            </div>
          ) : (
            <>
              {/* From */}
              <div className="rounded-xl border p-3 transition-colors focus-within:border-ring/60">
                <div className="flex items-center justify-between gap-2">
                  <Label htmlFor="convert-from" className="text-xs text-muted-foreground">
                    {t('convert.fromLabel')}
                  </Label>
                  <span className="text-xs text-muted-foreground tabular-nums">
                    {t('convert.balance', {
                      amount: trim(Number(availableFrom)),
                      asset: defaultedFrom,
                    })}
                  </span>
                </div>
                <div className="mt-2 flex items-center justify-between gap-3">
                  <TokenSelect
                    id="convert-from"
                    value={defaultedFrom}
                    codes={codes}
                    disabledCode={defaultedTo}
                    balances={balances}
                    onChange={setFromAsset}
                  />
                  <div className="min-w-0 flex-1 text-right">
                    <input
                      inputMode="decimal"
                      autoComplete="off"
                      placeholder="0.00"
                      value={amount}
                      onChange={(e) => setAmount(e.target.value.replace(',', '.'))}
                      aria-label={t('convert.amountLabel')}
                      aria-invalid={amount !== '' && !amountValid ? true : undefined}
                      className="w-full min-w-0 border-none bg-transparent text-right text-2xl font-semibold tracking-tight tabular-nums outline-none placeholder:text-muted-foreground/60"
                    />
                  </div>
                </div>
                <div
                  className="mt-2 flex gap-1"
                  role="group"
                  aria-label={t('trading.form.percentLabel')}
                >
                  {PERCENT_STEPS.map((pct) => (
                    <button
                      key={pct}
                      type="button"
                      onClick={() => setSize(pct)}
                      className="inline-flex h-6 cursor-pointer items-center rounded-full bg-secondary px-2 text-xs font-medium text-secondary-foreground transition-colors outline-none hover:bg-accent focus-visible:ring-[3px] focus-visible:ring-ring/50"
                    >
                      {pct}%
                    </button>
                  ))}
                </div>
                {amount !== '' && !amountValid && (
                  <p role="alert" className="mt-2 text-sm text-destructive">
                    {amount === ''
                      ? t('convert.validation.amountRequired')
                      : t('convert.validation.amountPositive')}
                  </p>
                )}
              </div>

              {/* Flip */}
              <div className="relative z-10 -my-3 flex items-center justify-center">
                <Button
                  type="button"
                  variant="outline"
                  size="icon"
                  className="size-9 rounded-full border"
                  aria-label={t('convert.swap')}
                  disabled={defaultedFrom === '' || defaultedTo === ''}
                  onClick={swap}
                >
                  <ArrowUpDown
                    aria-hidden
                    className="size-4 transition-transform duration-200 ease-out motion-reduce:transition-none"
                    style={{ transform: `rotate(${flipCount * 180}deg)` }}
                  />
                </Button>
              </div>

              {/* To */}
              <div className="rounded-xl border p-3 transition-colors focus-within:border-ring/60">
                <div className="flex items-center justify-between gap-2">
                  <Label htmlFor="convert-to" className="text-xs text-muted-foreground">
                    {t('convert.toLabel')}
                  </Label>
                  <span className="text-xs text-muted-foreground tabular-nums">
                    {t('convert.balance', {
                      amount: trim(Number(availableTo)),
                      asset: defaultedTo,
                    })}
                  </span>
                </div>
                <div className="mt-2 flex items-center justify-between gap-3">
                  <TokenSelect
                    id="convert-to"
                    value={defaultedTo}
                    codes={codes}
                    disabledCode={defaultedFrom}
                    balances={balances}
                    onChange={setToAsset}
                  />
                  <p
                    className={cn(
                      'min-w-0 flex-1 truncate text-right text-2xl font-semibold tracking-tight tabular-nums',
                      quote ? 'text-foreground' : 'text-muted-foreground/60',
                    )}
                    aria-live="polite"
                  >
                    {quote ? (
                      <>
                        {trim(Number(quote.toAmount))}
                        {expired && (
                          <span className="ml-2 align-middle text-sm font-normal text-destructive">
                            {t('convert.expired')}
                          </span>
                        )}
                      </>
                    ) : quoteQuery.isFetching ? (
                      <Skeleton className="skeleton-shimmer ml-auto h-7 w-28" />
                    ) : (
                      '0.00'
                    )}
                  </p>
                </div>
              </div>

              {/* Quote strip: rate + refresh + expiry ring */}
              {quote && (
                <div className="mt-3 flex flex-wrap items-center justify-between gap-2 rounded-lg border px-3 py-2 text-sm">
                  <span className="text-muted-foreground tabular-nums">
                    {t('convert.rate', {
                      from: quote.fromAsset,
                      price: trim(Number(quote.price)),
                      to: quote.toAsset,
                    })}
                  </span>
                  <span className="flex items-center gap-1">
                    <Button
                      type="button"
                      variant="ghost"
                      size="icon"
                      className="size-7"
                      aria-label={t('convert.refresh')}
                      onClick={() => void quoteQuery.refetch()}
                    >
                      <RefreshCw
                        aria-hidden
                        className={cn(
                          'size-3.5',
                          quoteQuery.isFetching && 'animate-spin motion-reduce:animate-none',
                        )}
                      />
                    </Button>
                    <ExpiryRing expiresAt={quote.expiresAt} now={now} />
                  </span>
                </div>
              )}

              {quote && routePath.length > 1 && (
                <div
                  className="mt-3 flex flex-wrap items-center gap-1.5"
                  aria-label={t('convert.routeLabel')}
                >
                  {routePath.map((asset, i) => (
                    <span key={`${asset}-${i}`} className="flex items-center gap-1.5">
                      {i > 0 && (
                        <ArrowRight aria-hidden className="size-3.5 text-muted-foreground" />
                      )}
                      <span
                        className={
                          i === 0 || i === routePath.length - 1
                            ? 'rounded-md border px-1.5 py-0.5 text-xs font-medium'
                            : 'rounded-md bg-muted px-1.5 py-0.5 text-xs text-muted-foreground'
                        }
                      >
                        {asset}
                      </span>
                    </span>
                  ))}
                </div>
              )}

              {errorText && (
                <p role="alert" className="mt-3 text-sm text-destructive">
                  {errorText}
                </p>
              )}

              <Button
                type="button"
                className="mt-4 h-11 text-base"
                disabled={expired || execute.isPending || quoteQuery.isFetching || !amountValid}
                onClick={() => setConfirmOpen(true)}
              >
                {expired
                  ? t('convert.expired')
                  : execute.isPending
                    ? t('convert.executing')
                    : t('convert.execute')}
              </Button>
              {expired && (
                <Button
                  type="button"
                  variant="outline"
                  className="mt-2 h-10"
                  onClick={() => void quoteQuery.refetch()}
                >
                  <RefreshCw aria-hidden className="size-4" />
                  {t('convert.requote')}
                </Button>
              )}
              {!amountValid && !quote && (
                <p className="mt-3 text-center text-sm text-muted-foreground">
                  {t('convert.quoteWaiting')}
                </p>
              )}
            </>
          )}
        </CardContent>
      </Card>

      {/* Review dialog: the quote is single-use; one confirmation, then the gesture executes. */}
      <AlertDialog open={confirmOpen} onOpenChange={setConfirmOpen}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>{t('convert.confirmTitle')}</AlertDialogTitle>
            <AlertDialogDescription>{t('convert.confirmDescription')}</AlertDialogDescription>
          </AlertDialogHeader>
          {quote && (
            <div className="flex flex-col gap-1.5 rounded-lg border px-3 py-2.5 text-sm">
              <div className="flex items-center justify-between gap-4">
                <span className="text-muted-foreground">{t('convert.fromLabel')}</span>
                <span className="font-medium tabular-nums">
                  {trim(Number(quote.fromAmount))} {quote.fromAsset}
                </span>
              </div>
              <div className="flex items-center justify-between gap-4">
                <span className="text-muted-foreground">{t('convert.receiveLabel')}</span>
                <span className="font-medium tabular-nums">
                  {trim(Number(quote.toAmount))} {quote.toAsset}
                </span>
              </div>
              <div className="mt-1 flex items-center justify-between gap-4 border-t pt-2">
                <span className="font-medium">{t('convert.quoteTitle')}</span>
                <span className="tabular-nums">
                  {t('convert.rate', {
                    from: quote.fromAsset,
                    price: trim(Number(quote.price)),
                    to: quote.toAsset,
                  })}
                </span>
              </div>
            </div>
          )}
          {expired && (
            <p role="alert" className="text-sm text-destructive">
              {t('convert.errors.ConvertQuoteExpired')}
            </p>
          )}
          <AlertDialogFooter>
            <AlertDialogCancel>{t('convert.cancel')}</AlertDialogCancel>
            <AlertDialogAction
              disabled={!canConfirm}
              onClick={(event) => {
                event.preventDefault()
                onExecute()
              }}
            >
              {execute.isPending ? t('convert.executing') : t('convert.execute')}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </div>
  )
}

/** Token select with brand art + balance in the dropdown; value row shows glyph + code. */
function TokenSelect({
  id,
  value,
  codes,
  disabledCode,
  balances,
  onChange,
}: {
  id: string
  value: string
  codes: string[]
  disabledCode: string
  balances: Map<string, string>
  onChange: (code: string) => void
}) {
  return (
    <Select value={value} onValueChange={onChange}>
      <SelectTrigger id={id} className="h-auto w-fit max-w-44 shrink-0 gap-1.5 px-2.5 py-2">
        <SelectValue>
          <span className="flex min-w-0 items-center gap-2">
            <AssetIcon assetCode={value} />
            <span className="truncate font-semibold">{value}</span>
          </span>
        </SelectValue>
      </SelectTrigger>
      <SelectContent>
        {codes.map((code) => (
          <SelectItem key={code} value={code} disabled={code === disabledCode}>
            <span className="flex items-center gap-2">
              <AssetIcon assetCode={code} />
              <span>{code}</span>
              {balances.get(code) != null && (
                <span className="text-xs text-muted-foreground tabular-nums">
                  {trim(Number(balances.get(code)))}
                </span>
              )}
            </span>
          </SelectItem>
        ))}
      </SelectContent>
    </Select>
  )
}

/** Plain grouped number, up to 8dp, no trailing-zero noise. */
function trim(value: number): string {
  if (!Number.isFinite(value)) return '—'
  return new Intl.NumberFormat('en-US', { maximumFractionDigits: 8 }).format(value)
}
