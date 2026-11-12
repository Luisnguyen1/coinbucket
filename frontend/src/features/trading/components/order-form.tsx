import { Link } from '@tanstack/react-router'
import { ChevronDown, Minus, Plus } from 'lucide-react'
import { useEffect, useMemo, useRef, useState } from 'react'
import { useTranslation } from 'react-i18next'
import { toast } from 'sonner'

import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from '@/components/ui/select'
import { Skeleton } from '@/components/ui/skeleton'
import { Tabs, TabsList, TabsTrigger } from '@/components/ui/tabs'
import { cn } from '@/lib/utils'

import { newIdempotencyKey, usePlaceOrder } from '../api/mutations'
import type {
  AssetBalance,
  OrderSide,
  OrderType,
  StpMode,
  TimeInForce,
  TradingFees,
  TradingPair,
} from '../api/types'
import { dec, feeEstimate, orderTotal, sizeByPercent } from '../lib/math'
import { useTerminalFormat } from '../lib/format'
import { orderErrorCopy, reasonCopy, type TFn } from './order-copy'
import { issueForField, validateOrderForm, type OrderFormInput } from '../lib/validation'

export type PriceFill = { price: string; nonce: number }

/** Wire order types (TradingEnumNames): "limit" | "market" | "stopLimit". */
const ORDER_TYPES = [
  { value: 'limit', labelKey: 'trading.form.typeLimit' },
  { value: 'market', labelKey: 'trading.form.typeMarket' },
  { value: 'stopLimit', labelKey: 'trading.form.typeStopLimit' },
] as const satisfies readonly { value: OrderType; labelKey: string }[]

const TIF_OPTIONS = [
  { value: 'gtc', labelKey: 'trading.form.tifGtc' },
  { value: 'ioc', labelKey: 'trading.form.tifIoc' },
  { value: 'fok', labelKey: 'trading.form.tifFok' },
] as const satisfies readonly { value: TimeInForce; labelKey: string }[]

/** STP mode → i18n key (wire words are camelCase: "cancelNewest", …). */
const STP_KEYS = {
  none: 'trading.form.stp_none',
  cancelNewest: 'trading.form.stp_cancelnewer',
  cancelOldest: 'trading.form.stp_cancelolder',
  cancelBoth: 'trading.form.stp_cancelboth',
} as const satisfies Record<StpMode, string>

const PERCENTS = [25, 50, 75, 100] as const

/**
 * Limit / Market / Stop-limit ticket with buy/sell sides, live balances,
 * tick/step-aware math, %-quick sizing, server-mirroring validation and
 * idempotent submission (fresh Idempotency-Key per gesture).
 */
export function OrderForm({
  pair,
  halted,
  balances,
  bestBid,
  bestAsk,
  fees,
  priceFill,
  isAuthenticated,
}: {
  pair: TradingPair
  halted: boolean
  /** Live balances (base + quote), refreshed by BalancesChanged. */
  balances: AssetBalance[] | undefined
  /** Market-order reference prices from the book. */
  bestBid: string | null
  bestAsk: string | null
  /** Fee schedule for the estimate line (maker for resting, taker for market). */
  fees: TradingFees | undefined
  /** Price clicked in the book: fills + focuses the price input. */
  priceFill: PriceFill | null
  isAuthenticated: boolean
}) {
  const { t } = useTranslation()
  const fmt = useTerminalFormat()
  const placeOrder = usePlaceOrder()
  // Copy helpers take runtime-composed keys (reason codes, issue keys).
  const tAny = t as unknown as TFn

  const [side, setSide] = useState<OrderSide>('buy')
  const [type, setType] = useState<OrderType>('limit')
  const [timeInForce, setTimeInForce] = useState<TimeInForce>('gtc')
  const [stp, setStp] = useState<StpMode>('none')
  const [showAdvanced, setShowAdvanced] = useState(false)
  const [price, setPrice] = useState('')
  const [quantity, setQuantity] = useState('')
  const [stopPrice, setStopPrice] = useState('')
  const [submitted, setSubmitted] = useState(false)

  const priceInputRef = useRef<HTMLInputElement>(null)

  const baseBalance = balances?.find((b) => b.assetCode === pair.baseAsset)
  const quoteBalance = balances?.find((b) => b.assetCode === pair.quoteAsset)
  const available = side === 'buy' ? quoteBalance?.available : baseBalance?.available

  // Book price click → fill + focus (nonce allows repeated clicks of the same
  // price). State adjusts during render (derived-state pattern) so the fill is
  // applied in the same commit as the click; focus happens in the effect below.
  const [appliedFillNonce, setAppliedFillNonce] = useState<number | null>(null)
  if (priceFill && priceFill.nonce !== appliedFillNonce) {
    setAppliedFillNonce(priceFill.nonce)
    setPrice(priceFill.price)
    if (type === 'market') setType('limit')
  }

  useEffect(() => {
    if (appliedFillNonce !== null) priceInputRef.current?.focus()
  }, [appliedFillNonce])

  const referencePrice = type === 'market' ? (side === 'buy' ? bestAsk : bestBid) : price
  const total = useMemo(
    () => (referencePrice && quantity ? orderTotal(referencePrice, quantity) : ''),
    [referencePrice, quantity],
  )
  /** Market orders take; resting limit orders make (unless they cross). Bps → fraction. */
  const feeRate = fees ? (type === 'market' ? fees.takerBps : fees.makerBps) / 10_000 : undefined

  const input: OrderFormInput = { side, type, timeInForce, stp, price, quantity, stopPrice }
  const issues = useMemo(
    () => validateOrderForm(input, pair),
    // eslint-disable-next-line react-hooks/exhaustive-deps -- the primitive fields below ARE the input
    [side, type, price, quantity, stopPrice, pair],
  )
  const showErrors = submitted || placeOrder.isError

  const disabled = halted || !isAuthenticated

  function applyPercent(percent: number) {
    if (!available) return
    const sized = sizeByPercent({
      side,
      percent,
      available,
      price: referencePrice,
      stepSize: pair.stepSize,
    })
    if (sized) setQuantity(sized)
  }

  function stepPrice(direction: 1 | -1) {
    const current = dec(price) ?? dec('0')!
    const next = current.plus(dec(pair.tickSize)!.mul(direction))
    setPrice(next.lte(0) ? '' : next.toFixed())
  }

  function stepQuantity(direction: 1 | -1) {
    const current = dec(quantity) ?? dec('0')!
    const next = current.plus(dec(pair.stepSize)!.mul(direction))
    setQuantity(next.lte(0) ? '' : next.toFixed())
  }

  function handleSubmit(event: React.FormEvent) {
    event.preventDefault()
    setSubmitted(true)
    if (issues.length > 0 || disabled) return

    placeOrder.mutate(
      {
        idempotencyKey: newIdempotencyKey(),
        // Wire contract (PlaceOrderRequest): nullable fields are sent as null,
        // and a market order must carry NO timeInForce/price/stopPrice (the
        // backend rejects it with Trading.MarketOrderFields otherwise).
        request: {
          pair: pair.symbol,
          side,
          type,
          timeInForce: type === 'market' ? null : timeInForce,
          quantity,
          price: type === 'market' ? null : price,
          stopPrice: type === 'stopLimit' ? stopPrice : null,
          stp: stp === 'none' ? null : stp,
          clientOrderId: null,
        },
      },
      {
        onSuccess: (result) => {
          if (result.reason) {
            toast.error(
              reasonCopy(result.reason, tAny, {
                required: total || quantity,
                available: available ?? '0',
                quote: pair.quoteAsset,
              }),
            )
          } else {
            toast.success(
              t('trading.toast.placed', {
                side: t(`trading.side.${side}`),
                quantity,
                base: pair.baseAsset,
              }),
            )
            setQuantity('')
          }
        },
        onError: (error) => {
          toast.error(orderErrorCopy(error, tAny))
        },
      },
    )
  }

  return (
    <form
      className="flex min-h-0 flex-col gap-3 p-3"
      onSubmit={handleSubmit}
      aria-label={t('trading.form.title')}
    >
      <Tabs value={type} onValueChange={(value) => setType(value as OrderType)}>
        <TabsList className="w-full">
          {ORDER_TYPES.map(({ value, labelKey }) => (
            <TabsTrigger key={value} value={value} className="text-xs">
              {t(labelKey)}
            </TabsTrigger>
          ))}
        </TabsList>
      </Tabs>

      {/* Buy/Sell side toggle — direction colors are reserved for exactly this. */}
      <div
        className="grid grid-cols-2 gap-1 rounded-lg bg-muted p-1"
        role="group"
        aria-label={t('trading.form.sideLabel')}
      >
        {(['buy', 'sell'] as const).map((option) => (
          <button
            key={option}
            type="button"
            aria-pressed={side === option}
            onClick={() => setSide(option)}
            className={cn(
              'h-8 rounded-md text-sm font-medium transition-colors',
              side !== option && 'text-muted-foreground hover:text-foreground',
              side === option && option === 'buy' && 'bg-up/15 text-up',
              side === option && option === 'sell' && 'bg-down/15 text-down',
            )}
          >
            {t(`trading.side.${option}`)}
          </button>
        ))}
      </div>

      <div className="flex items-center justify-between text-xs">
        <span className="text-muted-foreground">{t('trading.form.available')}</span>
        {isAuthenticated ? (
          <span className="tabular-nums">
            {available !== undefined
              ? `${fmt.amount(available, 6)} ${side === 'buy' ? pair.quoteAsset : pair.baseAsset}`
              : '—'}
          </span>
        ) : (
          <Link to="/login" className="text-link underline-offset-4 hover:underline">
            {t('nav.login')}
          </Link>
        )}
      </div>

      {type === 'stopLimit' && (
        <Field
          label={t('trading.form.stopPrice', { quote: pair.quoteAsset })}
          error={showErrors ? t0(issueForField(issues, 'stopPrice'), tAny) : undefined}
        >
          <Input
            value={stopPrice}
            onChange={(e) => setStopPrice(e.target.value)}
            inputMode="decimal"
            autoComplete="off"
            placeholder="0"
            aria-label={t('trading.form.stopPrice', { quote: pair.quoteAsset })}
            className="h-9 text-right tabular-nums"
            aria-invalid={(showErrors && !!issueForField(issues, 'stopPrice')) || undefined}
            disabled={disabled}
          />
        </Field>
      )}

      {type !== 'market' ? (
        <Field
          label={t('trading.form.price', { quote: pair.quoteAsset })}
          error={showErrors ? t0(issueForField(issues, 'price'), tAny) : undefined}
        >
          <StepButtons
            onMinus={() => stepPrice(-1)}
            onPlus={() => stepPrice(1)}
            disabled={disabled}
          />
          <Input
            ref={priceInputRef}
            value={price}
            onChange={(e) => setPrice(e.target.value)}
            inputMode="decimal"
            autoComplete="off"
            placeholder="0"
            aria-label={t('trading.form.price', { quote: pair.quoteAsset })}
            className="h-9 pr-16 text-right tabular-nums"
            aria-invalid={(showErrors && !!issueForField(issues, 'price')) || undefined}
            disabled={disabled}
          />
        </Field>
      ) : (
        <p className="text-xs text-muted-foreground">
          {t('trading.form.marketHint', { quote: pair.quoteAsset })}
          {referencePrice ? ` ≈ ${fmt.amount(referencePrice, 8)}` : ''}
        </p>
      )}

      <Field
        label={t('trading.form.quantity', { base: pair.baseAsset })}
        error={showErrors ? t0(issueForField(issues, 'quantity'), tAny) : undefined}
      >
        <StepButtons
          onMinus={() => stepQuantity(-1)}
          onPlus={() => stepQuantity(1)}
          disabled={disabled}
        />
        <Input
          value={quantity}
          onChange={(e) => setQuantity(e.target.value)}
          inputMode="decimal"
          autoComplete="off"
          placeholder="0"
          aria-label={t('trading.form.quantity', { base: pair.baseAsset })}
          className="h-9 pr-16 text-right tabular-nums"
          aria-invalid={(showErrors && !!issueForField(issues, 'quantity')) || undefined}
          disabled={disabled}
        />
      </Field>

      <div
        className="grid grid-cols-4 gap-1"
        role="group"
        aria-label={t('trading.form.percentLabel')}
      >
        {PERCENTS.map((percent) => (
          <Button
            key={percent}
            type="button"
            size="sm"
            variant="outline"
            className="h-6 text-[11px] tabular-nums"
            disabled={disabled}
            onClick={() => applyPercent(percent)}
          >
            {percent}%
          </Button>
        ))}
      </div>

      <div className="flex items-center justify-between text-xs">
        <span className="text-muted-foreground">
          {t('trading.form.total', { quote: pair.quoteAsset })}
        </span>
        <span className="tabular-nums">
          {total ? fmt.amount(total, 2) : '—'}
          {total && feeRate !== undefined ? (
            <span className="ml-2 text-muted-foreground">
              {t('trading.form.fee')} ≈ {fmt.amount(feeEstimate(total, feeRate), 4)}
            </span>
          ) : null}
        </span>
      </div>
      {showErrors && issueForField(issues, 'total') && (
        <p className="text-xs text-destructive" role="alert">
          {t0(issueForField(issues, 'total'), tAny)}
        </p>
      )}

      {/* Advanced: time-in-force + STP, collapsed by default. */}
      <div>
        <button
          type="button"
          className="flex w-full items-center justify-between text-xs text-muted-foreground hover:text-foreground"
          aria-expanded={showAdvanced}
          onClick={() => setShowAdvanced((open) => !open)}
        >
          {t('trading.form.advanced')}
          <ChevronDown
            aria-hidden
            className={cn('size-4 transition-transform', showAdvanced && 'rotate-180')}
          />
        </button>
        {showAdvanced && (
          <div className="mt-2 grid grid-cols-2 gap-2">
            <Select
              value={timeInForce}
              onValueChange={(value) => setTimeInForce(value as TimeInForce)}
            >
              <SelectTrigger className="h-8 text-xs" aria-label={t('trading.form.tif')}>
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {TIF_OPTIONS.map(({ value, labelKey }) => (
                  <SelectItem key={value} value={value}>
                    {t(labelKey)}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
            <Select value={stp} onValueChange={(value) => setStp(value as StpMode)}>
              <SelectTrigger className="h-8 text-xs" aria-label={t('trading.form.stp')}>
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {(Object.keys(STP_KEYS) as StpMode[]).map((mode) => (
                  <SelectItem key={mode} value={mode}>
                    {t(STP_KEYS[mode])}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
        )}
      </div>

      <Button
        type="submit"
        disabled={disabled}
        className={cn(
          'h-10 font-semibold',
          side === 'buy'
            ? 'bg-up text-[oklch(0.16_0.05_158)] hover:bg-up/90'
            : 'bg-down text-white hover:bg-down/90',
        )}
      >
        {halted
          ? t('trading.form.haltedSubmit')
          : isAuthenticated
            ? t(`trading.form.submit_${side}`, { base: pair.baseAsset })
            : t('trading.form.loginToTrade')}
      </Button>
      {placeOrder.isPending && <Skeleton className="h-3 w-full" aria-hidden />}
    </form>
  )
}

function Field({
  label,
  error,
  children,
}: {
  label: string
  error: string | undefined
  children: React.ReactNode
}) {
  return (
    <label className="flex flex-col gap-1 text-xs">
      <span className="text-muted-foreground">{label}</span>
      <div className="relative">{children}</div>
      {error && (
        <span className="text-destructive" role="alert">
          {error}
        </span>
      )}
    </label>
  )
}

function StepButtons({
  onMinus,
  onPlus,
  disabled,
}: {
  onMinus: () => void
  onPlus: () => void
  disabled: boolean
}) {
  return (
    <span className="absolute inset-y-0 right-1 flex items-center gap-0.5">
      <button
        type="button"
        aria-label="-"
        disabled={disabled}
        onClick={onMinus}
        className="flex size-6 items-center justify-center rounded text-muted-foreground transition-colors hover:bg-accent hover:text-foreground disabled:opacity-40"
      >
        <Minus aria-hidden className="size-3" />
      </button>
      <button
        type="button"
        aria-label="+"
        disabled={disabled}
        onClick={onPlus}
        className="flex size-6 items-center justify-center rounded text-muted-foreground transition-colors hover:bg-accent hover:text-foreground disabled:opacity-40"
      >
        <Plus aria-hidden className="size-3" />
      </button>
    </span>
  )
}

function t0(issue: { key: string; values?: Record<string, string | number> } | undefined, t: TFn) {
  if (!issue) return undefined
  return t(issue.key, issue.values)
}
